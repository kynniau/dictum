using NAudio.Wave;

namespace Dictum.Audio;

/// <summary>
/// The timing layer of the system-audio ("Others") track, shared by Dictum.Windows' LoopbackCapture and Dictum.Mac's
/// ProcessTapCapture: it places batches of device audio on the session clock by when they arrived, fills a gap in delivery
/// with silence from the clock, advances idle progress behind the clock, and fills the tail at Stop. Each capture keeps only
/// its device transport, its threading and its failure handling; this type is not thread-safe (callers hold their own lock).
/// </summary>
public sealed class TimestampedTrack
{
    /// <summary>
    /// The packet grace: a batch that starts more than this after the track's end is preceded by silence, idle progress
    /// trails the clock by this much, and a stall fills silence up to this far behind the clock.
    /// </summary>
    /// <remarks>
    /// simplification: a fixed packet grace (250 ms) and stall threshold (<see cref="Stall"/>, 500 ms), not measured per device.
    /// Ceiling (the known limit): a packet batch delayed longer than the 250 ms grace (for example a near-second stall under
    /// heavy load) lands after the silence <see cref="Pulse"/> synthesised, so its speech is kept but shifted later by the
    /// excess delay, and the track can run that much past Stop (pinned in TimestampedTrackTests). Retire when device latency
    /// measurements set these per device, or when the segmenter can cut pauses from the clock without zeros.
    /// </remarks>
    public static readonly TimeSpan Grace = TimeSpan.FromMilliseconds(250);

    /// <summary>How far the track's end may trail the clock, with nothing waiting, before <see cref="Pulse"/> fills silence
    /// (to <see cref="Grace"/> behind the clock). Exactly this much is still within the threshold.</summary>
    public static readonly TimeSpan Stall = TimeSpan.FromMilliseconds(500);

    private readonly LoopbackAudioBuffer _audio;
    private readonly int _rate, _align;
    private bool _anchored;

    public TimestampedTrack(WaveFormat format, TimeSpan origin)
        : this(SampleDecoder.EncodingOf(format), format.Channels, format.SampleRate, format.BlockAlign, origin) { }

    /// <param name="blockAlign">Bytes per interleaved frame (every sample of one instant).</param>
    public TimestampedTrack(SampleEncoding encoding, int channels, int sampleRate, int blockAlign, TimeSpan origin)
    {
        _audio = new LoopbackAudioBuffer(encoding, channels, sampleRate, blockAlign, origin);
        _rate = sampleRate;
        _align = blockAlign;
    }

    public float CurrentLevel => _audio.CurrentLevel;

    /// <summary>Where the audio appended so far ends, on the session clock.</summary>
    public TimeSpan End => _audio.End;

    /// <summary>
    /// The track's progress. <paramref name="idleNow"/> is the clock now when the capture is running and its transport holds
    /// nothing unread, or null otherwise: then an idle track (no buffered speech) reports silence up to
    /// <see cref="Grace"/> behind the clock, without committing zeros a later batch could cover.
    /// </summary>
    public CaptureProgress Progress(TimeSpan? idleNow)
    {
        var progress = _audio.Progress;
        if (idleNow is { } now && progress.PendingStart >= _audio.End)
        {
            var idle = now - Grace;
            if (idle > progress.PendingStart) return new(CaptureActivity.Silent, idle);
        }
        return progress;
    }

    /// <summary>
    /// Appends one batch of whole frames whose last byte arrived at <paramref name="lastArrival"/>. The batch is taken to
    /// start at the arrival less its own duration (the transports give no per-packet device time): the first batch anchors
    /// the track there, and a later one that starts more than <see cref="Grace"/> after the track's end is preceded by
    /// silence. Shorter discrepancies are scheduling jitter and add nothing.
    /// </summary>
    public void AppendBatch(TimeSpan lastArrival, IReadOnlyList<ReadOnlyMemory<byte>> parts)
    {
        long bytes = 0;
        foreach (var part in parts) bytes += part.Length;
        if (bytes == 0) return;
        var start = lastArrival - TimeSpan.FromSeconds(bytes / _align / (double)_rate);
        if (!_anchored)
        {
            _audio.Anchor(start);
            _anchored = true;
        }
        if (start - _audio.End > Grace) _audio.FillSilence(start);
        foreach (var part in parts) _audio.Append(part.Span);
    }

    /// <summary>
    /// The capture's periodic pulse, after it has appended what its transport held. Once anchored, with nothing
    /// <paramref name="pending"/> in the transport and the track's end more than <see cref="Stall"/> behind
    /// <paramref name="now"/>, fills silence to <see cref="Grace"/> behind the clock (the known limit is on <see cref="Grace"/>).
    /// </summary>
    public void Pulse(TimeSpan now, bool pending)
    {
        if (_anchored && !pending && now - _audio.End > Stall) _audio.FillSilence(now - Grace);
    }

    public void SegmentAtPauses(double threshold, Action<CapturedAudio, CutReason, TimeSpan> part) => _audio.SegmentAtPauses(threshold, part);

    /// <summary>A clean stop, after the transport's last batch is appended: silence to <paramref name="boundary"/>, then the tail.</summary>
    public (CapturedAudio Part, TimeSpan Offset) Stop(TimeSpan boundary)
    {
        _audio.FillSilence(boundary);
        return _audio.Seal();
    }

    /// <summary>The tail as it stands, with no silence added (a failed capture).</summary>
    public (CapturedAudio Part, TimeSpan Offset) Seal() => _audio.Seal();
}
