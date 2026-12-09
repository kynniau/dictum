using System.Diagnostics;
using Dictum.Audio;
using Dictum.Mac.Audio;
using Dictum.Meetings.Import;
using NAudio.Wave;

namespace Dictum.Tests;

/// <summary>
/// The Mac import decoder (ExtAudioFileDecoder) on real files: each fixture is synthesised here as a WAV tone and encoded by
/// macOS's own /usr/bin/afconvert, so no binary is committed. Each format must decode to 16 kHz mono that is still the tone
/// (level and pitch), not merely decode without an exception. Runs only on macOS.
/// </summary>
public sealed class MacImportDecoderTests(ITestOutputHelper output) : IDisposable
{
    private const string Afconvert = "/usr/bin/afconvert";
    private const string Lsof = "/usr/sbin/lsof";
    private const double Tone = 440, Amplitude = .25;
    private static readonly double ToneRms = Amplitude / Math.Sqrt(2);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dictum-decoder-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    // file type and data format as afconvert -hf names them; a mono 44.1 kHz, a stereo 48 kHz and a mono 22.05 kHz source each.
    public static TheoryData<string, string, string, int, int> Formats() => new()
    {
        { ".m4a", "m4af", "aac", 44100, 1 }, { ".m4a", "m4af", "aac", 48000, 2 }, { ".m4a", "m4af", "aac", 22050, 1 },
        { ".aac", "adts", "aac", 44100, 1 }, { ".aac", "adts", "aac", 48000, 2 }, { ".aac", "adts", "aac", 22050, 1 },
        { ".flac", "flac", "flac", 44100, 1 }, { ".flac", "flac", "flac", 48000, 2 }, { ".flac", "flac", "flac", 22050, 1 },
        { ".mp4", "mp4f", "aac", 44100, 1 }, { ".mp4", "mp4f", "aac", 48000, 2 }, { ".mp4", "mp4f", "aac", 22050, 1 },
    };

    [Theory]
    [MemberData(nameof(Formats))]
    public void Each_format_decodes_to_16kHz_mono_that_is_still_the_tone(string extension, string fileType, string dataFormat, int rate, int channels)
    {
        var path = Encode(Wav("tone.wav", rate, channels, 1.0), "tone" + extension, fileType, dataFormat);
        var audio = new ExtAudioFileDecoder().Decode(path, CancellationToken.None);
        AssertTone(audio, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Wav_is_decoded_by_the_shared_core_path()
    {
        RequireMac();
        var path = Wav("stereo.wav", 48000, 2, 1.0);
        var audio = new ExtAudioFileDecoder().Decode(path);
        AssertTone(audio, TimeSpan.FromSeconds(1));
        Assert.Equal(new WavOnlyDecoder().Decode(path).Samples, audio.Samples);
    }

    [Fact]
    public void Mp3_decodes_like_afconverts_own_decode_of_a_system_mp3()
    {
        RequireAfconvert();
        // afconvert on this Mac has no MP3 encoder ("ExtAudioFileSetProperty ('cfmt') failed ('fmt?')", 09/12/2026), so the
        // fixture is an MP3 macOS ships; the reference is afconvert's decode of the same file to Float32 WAV.
        const string systemMp3 = "/System/Library/PrivateFrameworks/PersonalAudio.framework/Versions/A/Resources/Enrollment_1.mp3";
        Assert.SkipUnless(File.Exists(systemMp3), "No MP3 to decode: afconvert cannot encode MP3 and " + systemMp3 + " is absent.");
        Directory.CreateDirectory(_root);
        var mp3 = Path.Combine(_root, "system.mp3");
        File.Copy(systemMp3, mp3);
        var reference = Path.Combine(_root, "reference.wav");
        Run(Afconvert, "-f", "WAVE", "-d", "LEF32", mp3, reference);
        var decoded = new ExtAudioFileDecoder().Decode(mp3);
        var expected = new WavOnlyDecoder().Decode(reference);
        output.WriteLine($"mp3: {decoded.Samples.Length} samples, rms {Rms(decoded.Samples):0.0000}; reference {expected.Samples.Length}, rms {Rms(expected.Samples):0.0000}");
        Assert.True(decoded.Samples.Length > MonoResampler.WhisperRate / 2, "The MP3 decoded to under half a second.");
        Assert.InRange(decoded.Samples.Length, expected.Samples.Length - 1600, expected.Samples.Length + 1600);
        Assert.True(Rms(decoded.Samples) > 1e-3, "The MP3 decoded to silence.");
        Assert.InRange(Rms(decoded.Samples), Rms(expected.Samples) * .98, Rms(expected.Samples) * 1.02);
    }

    [Fact]
    public void A_path_with_spaces_and_non_ascii_characters_decodes()
    {
        var path = Encode(Wav("tone.wav", 44100, 1, 1.0), Path.Combine("a folder ü", "Réunion d’équipe 会议.m4a"), "m4af", "aac");
        AssertTone(new ExtAudioFileDecoder().Decode(path), TimeSpan.FromSeconds(1));
    }

    [Theory]
    [InlineData("garbage.m4a")]
    [InlineData("garbage.mp3")]
    [InlineData("garbage.flac")]
    public void Garbage_is_not_supported(string name)
    {
        RequireMac();
        var path = Write(name, System.Text.Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("this is not audio ", 200))));
        var error = Assert.Throws<NotSupportedException>(() => new ExtAudioFileDecoder().Decode(path));
        output.WriteLine(error.Message);
        Assert.False(IsOpen(path), "The native file was left open after the failed open.");
    }

    [Fact]
    public void A_zero_length_file_is_not_supported()
    {
        RequireMac();
        var path = Write("empty.m4a", []);
        output.WriteLine(Assert.Throws<NotSupportedException>(() => new ExtAudioFileDecoder().Decode(path)).Message);
    }

    [Fact]
    public void A_missing_file_is_not_found()
    {
        RequireMac();
        Assert.Throws<FileNotFoundException>(() => new ExtAudioFileDecoder().Decode(Path.Combine(_root, "missing.m4a")));
    }

    [Fact]
    public void Wma_is_not_supported_on_macos()
    {
        RequireAfconvert();
        // No WMA encoder exists here, so the fixture is an ASF header object (its GUID, 75B22630-668E-11CF-A6D9-00AA0062CE6C)
        // followed by filler: what a .wma file starts with. A real WMA file has not been tried.
        var asf = new byte[4096];
        new Guid("75B22630-668E-11CF-A6D9-00AA0062CE6C").ToByteArray().CopyTo(asf, 0);
        BitConverter.GetBytes(4096L).CopyTo(asf, 16);
        var path = Write("meeting.wma", asf);
        var error = Assert.Throws<NotSupportedException>(() => new ExtAudioFileDecoder().Decode(path));
        output.WriteLine(error.Message);
        // AudioToolbox lists no ASF or WMA file type at all on this Mac.
        var types = Run(Afconvert, "-hf"); // exits 2 after printing the list
        Assert.DoesNotContain("asf", types, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("wma", types, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(".m4a", "m4af", "aac")]
    [InlineData(".flac", "flac", "flac")]
    [InlineData(".aac", "adts", "aac")]
    public void A_truncated_file_fails_or_decodes_only_what_is_there(string extension, string fileType, string dataFormat)
    {
        var path = Encode(Wav("tone.wav", 44100, 1, 2.0), "whole" + extension, fileType, dataFormat);
        var bytes = File.ReadAllBytes(path);
        var truncated = Write("truncated" + extension, bytes[..(bytes.Length / 2)]);
        try
        {
            var audio = new ExtAudioFileDecoder().Decode(truncated);
            output.WriteLine($"{extension}: decoded {audio.Duration.TotalSeconds:0.000} s of 2 s");
            Assert.True(audio.Duration < TimeSpan.FromSeconds(1.9), "A half-length file decoded to the whole recording.");
        }
        catch (Exception error) when (error is NotSupportedException or InvalidDataException)
        {
            output.WriteLine($"{extension}: {error.GetType().Name}: {error.Message}");
        }
        Assert.False(IsOpen(truncated), "The native file was left open.");
    }

    [Fact]
    public void The_duration_cap_applies_and_releases_the_file()
    {
        var path = Encode(Wav("tone.wav", 44100, 1, 1.0), "tone.m4a", "m4af", "aac");
        var error = Assert.Throws<NotSupportedException>(() => new ExtAudioFileDecoder(TimeSpan.FromMilliseconds(50)).Decode(path));
        Assert.Contains("maximum duration", error.Message);
        Assert.False(IsOpen(path), "The native file was left open after the duration cap stopped the decode.");
    }

    [Fact]
    public void Cancellation_before_decoding_opens_nothing()
    {
        RequireMac();
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        // The path does not exist: reaching the open would throw FileNotFoundException instead.
        Assert.ThrowsAny<OperationCanceledException>(() => new ExtAudioFileDecoder().Decode(Path.Combine(_root, "missing.flac"), cancel.Token));
    }

    [Fact]
    public void Cancellation_mid_decode_stops_and_releases_the_file()
    {
        RequireLsof();
        // Twenty minutes of FLAC takes well over the 100 ms cancellation delay to decode (measured in the report).
        var path = Encode(Wav("long.wav", 8000, 1, 20 * 60), "long.flac", "flac", "flac");
        using var cancel = new CancellationTokenSource();
        var decoder = new ExtAudioFileDecoder();
        var clock = Stopwatch.StartNew();
        cancel.CancelAfter(TimeSpan.FromMilliseconds(100));
        Assert.ThrowsAny<OperationCanceledException>(() => decoder.Decode(path, cancel.Token));
        output.WriteLine($"cancelled after {clock.ElapsedMilliseconds} ms");
        Assert.False(IsOpen(path), "The native file was left open after cancellation.");
        var whole = Stopwatch.StartNew();
        // The resampler's filter holds back a few samples at the end (20 minutes decoded to 19:59.99988, 09/12/2026).
        Assert.InRange(decoder.Decode(path).Duration.TotalSeconds, 20 * 60 - .01, 20 * 60);
        output.WriteLine($"the whole decode took {whole.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void A_successful_decode_releases_the_file()
    {
        RequireLsof();
        var path = Encode(Wav("tone.wav", 44100, 1, 1.0), "tone.flac", "flac", "flac");
        using (var reader = new ExtAudioFileReader(path)) Assert.True(IsOpen(path), "lsof did not see the open file, so it cannot see a leak.");
        new ExtAudioFileDecoder().Decode(path);
        Assert.False(IsOpen(path), "The native file was left open after a successful decode.");
    }

    // The file opens, then the reader rejects it after the open: a CAF with a sample rate of 0 (the reader's own check), and
    // one in a codec nothing decodes ('zzzz', so setting the client format fails with 'fmt?', observed 10/12/2026).
    [Theory]
    [InlineData(0.0, "lpcm", "no audio channels or no sample rate")]
    [InlineData(16000.0, "zzzz", "kExtAudioFileProperty_ClientDataFormat")]
    public void A_file_rejected_after_it_opens_releases_the_file(double rate, string codec, string reason)
    {
        RequireMac();
        Assert.SkipUnless(File.Exists(Lsof), Lsof + " is missing, so an open file cannot be observed.");
        var readable = Write("readable.caf", Caf(16000, "lpcm"));
        using (new ExtAudioFileReader(readable)) Assert.True(IsOpen(readable), "lsof did not see the open file, so it cannot see a leak.");
        var path = Write("rejected.caf", Caf(rate, codec));
        var error = Assert.Throws<NotSupportedException>(() => new ExtAudioFileDecoder().Decode(path));
        output.WriteLine(error.Message);
        Assert.Contains(reason, error.Message);
        Assert.False(IsOpen(path), "The native file was left open after the reader rejected its format.");
    }

    // ---- Helpers ----

    /// <summary>A mono CAF (Apple's Core Audio Format: big-endian 'caff' header, 'desc' chunk, 'data' chunk) of 2000 silent 16-bit frames.</summary>
    private static byte[] Caf(double rate, string codec)
    {
        var bytes = new byte[8 + 12 + 32 + 12 + 4 + 4000];
        var span = bytes.AsSpan();
        "caff"u8.CopyTo(span); System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(span[4..], 1);
        "desc"u8.CopyTo(span[8..]); System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(span[12..], 32);
        var desc = span[20..];
        System.Buffers.Binary.BinaryPrimitives.WriteDoubleBigEndian(desc, rate);
        System.Text.Encoding.ASCII.GetBytes(codec).CopyTo(desc[8..]);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(desc[12..], codec == "lpcm" ? 2u : 0u); // signed integer
        foreach (var (offset, value) in new[] { (16, 2u), (20, 1u), (24, 1u), (28, codec == "lpcm" ? 16u : 0u) }) // bytes/packet, frames/packet, channels, bits
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(desc[offset..], value);
        "data"u8.CopyTo(span[52..]); System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(span[56..], 4 + 4000); // edit count, then samples
        return bytes;
    }

    private static void RequireMac() => Assert.SkipUnless(OperatingSystem.IsMacOS(), "Extended Audio File Services exist only on macOS.");

    private static void RequireAfconvert()
    {
        RequireMac();
        Assert.SkipUnless(File.Exists(Afconvert), Afconvert + " is missing, so no fixture can be encoded.");
    }

    private static void RequireLsof()
    {
        RequireAfconvert();
        Assert.SkipUnless(File.Exists(Lsof), Lsof + " is missing, so an open file cannot be observed.");
    }

    private static void AssertTone(CapturedAudio audio, TimeSpan expected)
    {
        // ADTS AAC carries no priming or padding record, so its 2112-frame encoder delay and last-packet padding stay in
        // (measured 1.115 s for 1 s at 22.05 kHz, 09/12/2026); MP4/M4A trim them. Hence the longer allowance above.
        Assert.InRange(audio.Duration.TotalSeconds, expected.TotalSeconds - .05, expected.TotalSeconds + .15);
        // The middle, away from encoder ramps: level within 15% of the tone's, and the pitch from upward zero crossings.
        var middle = audio.Samples.AsSpan(MonoResampler.WhisperRate / 5, audio.Samples.Length - 2 * MonoResampler.WhisperRate / 5);
        Assert.InRange(Rms(middle), ToneRms * .85, ToneRms * 1.15);
        var crossings = 0;
        for (var i = 1; i < middle.Length; i++) if (middle[i - 1] < 0 && middle[i] >= 0) crossings++;
        var frequency = crossings / (middle.Length / (double)MonoResampler.WhisperRate);
        Assert.InRange(frequency, Tone - 5, Tone + 5);
    }

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0;
        foreach (var s in samples) sum += s * s;
        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }

    private string Wav(string name, int rate, int channels, double seconds)
    {
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, name);
        using var writer = new WaveFileWriter(path, new WaveFormat(rate, 16, channels));
        var frames = (int)(rate * seconds);
        for (var i = 0; i < frames; i++)
        {
            var sample = (float)(Amplitude * Math.Sin(2 * Math.PI * Tone * i / rate));
            for (var c = 0; c < channels; c++) writer.WriteSample(sample);
        }
        return path;
    }

    private string Encode(string wav, string name, string fileType, string dataFormat)
    {
        RequireAfconvert();
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Run(Afconvert, "-f", fileType, "-d", dataFormat, wav, path);
        return path;
    }

    private string Write(string name, byte[] bytes)
    {
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    /// <summary>Whether this process holds <paramref name="path"/> open, as lsof sees it.</summary>
    private static bool IsOpen(string path)
    {
        if (!File.Exists(Lsof)) return false;
        var listing = Run(Lsof, "-n", "-P", "-Fn", "-p", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var name = Path.GetFileName(path);
        return listing.Split('\n').Any(line => line.StartsWith('n') && line.EndsWith(name, StringComparison.Ordinal));
    }

    private static string Run(string file, params string[] arguments)
    {
        var start = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var text = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        // lsof exits 1 when some descriptors cannot be described (its listing is still complete); afconvert -hf exits 2.
        if (process.ExitCode != 0 && file != Lsof && arguments is not ["-hf"]) Assert.Fail($"{file} {string.Join(' ', arguments)} exited {process.ExitCode}: {error.Result}");
        return text + error.Result;
    }
}
