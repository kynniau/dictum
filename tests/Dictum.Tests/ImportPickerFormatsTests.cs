using Dictum.Mac.Audio;
using Dictum.Meetings.Import;
using Dictum.Windows.Audio;
using Dictum.UI.Views.Meetings;

namespace Dictum.Tests;

/// <summary>The import picker offers what the platform's decoder reads, so a format the Mac cannot decode (WMA) is never offered there.</summary>
public sealed class ImportPickerFormatsTests
{
    private static readonly string[] WindowsToday = [".wav", ".mp3", ".m4a", ".mp4", ".flac", ".wma", ".aac"];
    private static readonly string[] WindowsPickerToday = ["*.wav", "*.mp3", "*.m4a", "*.mp4", "*.flac", "*.wma", "*.aac"];

    [Fact]
    public void Windows_decoder_reads_exactly_the_seven_formats_and_the_picker_patterns_are_unchanged()
    {
        var decoder = new MediaFoundationDecoder();
        Assert.Equal(WindowsToday, decoder.Extensions);
        Assert.Equal(WindowsPickerToday, MeetingsWindow.ImportPatterns(decoder.Extensions));
    }

    [Fact]
    public void Mac_decoder_offers_no_wma_and_the_other_six()
    {
        var extensions = new ExtAudioFileDecoder().Extensions;
        Assert.DoesNotContain(".wma", extensions);
        Assert.Equal(WindowsToday.Where(e => e != ".wma"), extensions);
        Assert.DoesNotContain("*.wma", MeetingsWindow.ImportPatterns(extensions));
    }

    [Fact]
    public void Wav_only_decoder_reads_wav_only()
    {
        Assert.Equal([".wav"], new WavOnlyDecoder().Extensions);
        Assert.Equal(["*.wav"], MeetingsWindow.ImportPatterns(new WavOnlyDecoder().Extensions));
    }

    [Fact]
    public void Picker_patterns_come_from_the_decoders_list()
    {
        Assert.Equal(["*.aaa", "*.bbb"], MeetingsWindow.ImportPatterns([".aaa", ".bbb"]));
        Assert.Empty(MeetingsWindow.ImportPatterns([]));
    }
}
