using Dictum.Audio;
using Dictum.Mac.Interop;
using Dictum.Meetings.Import;
using Dictum.Platform;
using NAudio.Wave;

namespace Dictum.Mac.Audio;

/// <summary>
/// The Mac import decoder: every file type the system's Extended Audio File Services can read (MP3, M4A/AAC, ADTS AAC, FLAC,
/// the audio track of MP4, CAF, AIFF and more), the Mac counterpart of Windows's MediaFoundationDecoder. WMA is not among
/// them: AudioToolbox has no ASF/WMA reader, so a .wma file fails to open like any other unreadable file.
/// </summary>
public sealed class ExtAudioFileDecoder(TimeSpan? maximumDuration = null) : IAudioDecoder
{
    // The 4-hour cap (and its simplification note), downmix, MonoResampler and cancellation checks are all WavOnlyDecoder's.
    private readonly WavOnlyDecoder _boundedDecoder = new(maximumDuration);

    // No .wma: see the type summary. The import picker offers exactly these.
    public IReadOnlyList<string> Extensions { get; } = [".wav", ".mp3", ".m4a", ".mp4", ".flac", ".aac"];

    public CapturedAudio Decode(string path) => Decode(path, CancellationToken.None);

    public CapturedAudio Decode(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // WAV parsing is shared with Core and Windows, so a WAV imports the same on every platform.
        if (string.Equals(Path.GetExtension(path), ".wav", StringComparison.OrdinalIgnoreCase))
            return _boundedDecoder.Decode(path, cancellationToken);
        using var reader = new ExtAudioFileReader(path);
        return _boundedDecoder.Decode(reader, cancellationToken);
    }
}

/// <summary>
/// An ExtAudioFile read as NAudio's <see cref="WaveStream"/>: interleaved Float32 at the file's own sample rate and channel
/// count (the system decodes and converts the sample type; CaptureBuffer then downmixes and resamples to 16 kHz mono exactly as
/// it does for WAV and the microphone). Sequential only. Disposing releases the native file on every path.
/// </summary>
internal sealed unsafe class ExtAudioFileReader : WaveStream
{
    private nint _file;
    private readonly WaveFormat _format;
    private readonly long _length;
    private long _position;

    public ExtAudioFileReader(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("The recording was not found.", path);
        var url = ExtAudioFile.FileUrl(path);
        if (url == 0) throw new NotSupportedException("This recording's path could not be opened by the macOS audio decoder.");
        int status;
        try { status = ExtAudioFile.OpenURL(url, out _file); }
        finally { CF.Release(url); }
        // An unreadable type ('typ?', AudioFile.h:147, which is what WMA gets) or a damaged file ('dta?', AudioFile.h:158).
        if (status != 0)
        {
            _file = 0; // ExtAudioFileOpenURL leaves the out reference null on failure; never dispose what it did not open.
            throw new NotSupportedException($"This recording could not be decoded on macOS (ExtAudioFileOpenURL: OSStatus {CoreAudio.Describe(status)}).");
        }
        try
        {
            var file = default(CoreAudio.StreamDescription);
            var size = (uint)sizeof(CoreAudio.StreamDescription);
            Check(ExtAudioFile.GetProperty(_file, ExtAudioFile.PropertyFileDataFormat, ref size, &file), "kExtAudioFileProperty_FileDataFormat");
            if (file.SampleRate <= 0 || file.ChannelsPerFrame == 0 || file.SampleRate > int.MaxValue)
                throw new NotSupportedException("This recording has no audio channels or no sample rate.");
            var rate = (int)Math.Round(file.SampleRate);
            var channels = (int)file.ChannelsPerFrame;
            var client = QueueFormat.Float(rate, channels);
            Check(ExtAudioFile.SetProperty(_file, ExtAudioFile.PropertyClientDataFormat, (uint)sizeof(CoreAudio.StreamDescription), &client),
                "kExtAudioFileProperty_ClientDataFormat");
            _format = WaveFormat.CreateIeeeFloatWaveFormat(rate, channels);
            long frames = 0;
            size = sizeof(long);
            // An estimate for some compressed files (ExtendedAudioFile.h:110); only Length uses it, never the decode loop.
            Check(ExtAudioFile.GetProperty(_file, ExtAudioFile.PropertyFileLengthFrames, ref size, &frames), "kExtAudioFileProperty_FileLengthFrames");
            _length = Math.Max(0, frames) * _format.BlockAlign;
        }
        catch
        {
            Release();
            throw;
        }
    }

    public override WaveFormat WaveFormat => _format;

    public override long Length => _length;

    public override bool CanSeek => false;

    public override long Position
    {
        get => _position;
        set => throw new NotSupportedException("This reader is sequential.");
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ObjectDisposedException.ThrowIf(_file == 0, this);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, buffer.Length - offset);
        var frames = (uint)(count / _format.BlockAlign);
        if (frames == 0) return 0;
        fixed (byte* data = buffer)
        {
            var list = new ExtAudioFile.AudioBufferList
            {
                NumberBuffers = 1,
                Buffer = new() { NumberChannels = (uint)_format.Channels, DataByteSize = frames * (uint)_format.BlockAlign, Data = data + offset },
            };
            var status = ExtAudioFile.Read(_file, ref frames, &list);
            if (status != 0) throw new InvalidDataException($"This recording could not be decoded on macOS (ExtAudioFileRead: OSStatus {CoreAudio.Describe(status)}).");
        }
        var bytes = checked((int)frames * _format.BlockAlign);
        _position += bytes;
        return bytes;
    }

    protected override void Dispose(bool disposing)
    {
        Release();
        base.Dispose(disposing);
    }

    private void Release()
    {
        var file = _file;
        _file = 0;
        if (file != 0) ExtAudioFile.Dispose(file);
    }

    private static void Check(int status, string property)
    {
        if (status != 0) throw new NotSupportedException($"This recording could not be decoded on macOS ({property}: OSStatus {CoreAudio.Describe(status)}).");
    }
}
