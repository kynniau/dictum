using Dictum.Audio;

namespace Dictum.Platform;

public interface IAudioDecoder
{
    /// <summary>The file extensions (lower case, with the dot) this decoder reads; the import picker offers exactly these.</summary>
    IReadOnlyList<string> Extensions { get; }

    /// <summary>Decode to 16 kHz mono samples, as required by CapturedAudio.</summary>
    CapturedAudio Decode(string path);

    CapturedAudio Decode(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var audio = Decode(path);
        cancellationToken.ThrowIfCancellationRequested();
        return audio;
    }
}
