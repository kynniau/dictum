using Dictum.Audio;

namespace Dictum.Mac.Audio;

/// <summary>
/// The system-audio track's decode, downmix, resample and pause-cut path, with each part's offset on the session clock.
/// Quiet blocks are delivered too, so an idle track stays continuous without holding speech behind it.
///
/// simplification: this is a copy of Dictum.Windows' LoopbackAudioBuffer (src/Dictum.Windows/Audio/LoopbackCapture.cs), taking
/// <see cref="CaptureFormat"/> instead of NAudio's WaveFormat and without the explicit packet anchors no capture passes; the rest
/// is line for line the same, so both tracks behave alike in a meeting. Ceiling: a fix to one copy must be made to the other by hand. Trigger to retire: the first change to either
/// copy, or the Mac loopback being wired in (after PR #119); then move the class to Dictum.Core/Audio, have both platforms use
/// it, and delete this file. Not done here because this lane may not edit Windows code.
/// </summary>
internal sealed class TapAudioBuffer
{
    private readonly SampleEncoding _encoding;
    private readonly int _channels, _inputRate, _align;
    private long _inputFrames;
    private readonly MonoResampler _resampler;
    private TimeSpan _origin;
    private readonly List<float> _pending = new();
    private readonly float[] _block = new float[CaptureBuffer.BlockSamples];
    private int _blockCount;
    private long _firstSample;
    private long _segmentOrigin;
    private TimeSpan _lastStart;
    private SpeechSegmenter? _segmenter;
    private Action<CapturedAudio, CutReason, TimeSpan>? _part;
    private double _threshold = .01;
    private bool _sealed;
    private CaptureActivity _activity = CaptureActivity.Silent;
    public float CurrentLevel { get; private set; }
    public TimeSpan End => _origin + TimeSpan.FromTicks(_inputFrames * TimeSpan.TicksPerSecond / _inputRate);
    private TimeSpan Start
    {
        get
        {
            var at = _origin + TimeSpan.FromTicks(_firstSample * 625);
            return at < _lastStart ? _lastStart : at;
        }
    }
    public CaptureProgress Progress => new(_activity, Start);

    public TapAudioBuffer(CaptureFormat format, TimeSpan origin)
    {
        _encoding = format.Encoding;
        _channels = Math.Max(1, format.Channels);
        _inputRate = format.SampleRate;
        _align = SampleDecoder.BytesPerSample(format.Encoding) * _channels;
        _resampler = new MonoResampler(format.SampleRate);
        _origin = origin;
    }

    /// <summary>Moves the track's start to the first packet's start, once, before any audio is appended.</summary>
    public void Anchor(TimeSpan at)
    {
        if (_inputFrames == 0 && at > _origin) _origin = at;
    }

    public void SegmentAtPauses(double threshold, Action<CapturedAudio, CutReason, TimeSpan> part)
    {
        if (_part is not null || _sealed) return;
        _threshold = threshold;
        _part = part;
        _segmenter = new SpeechSegmenter(threshold);
        // Start is normally immediately followed by segmentation. Preserve any earlier buffered audio.
        for (var i = 0; i + CaptureBuffer.BlockSamples <= _pending.Count; i += CaptureBuffer.BlockSamples)
            _segmenter.Add(Rms(_pending.GetRange(i, CaptureBuffer.BlockSamples)));
    }

    public void FillSilence(TimeSpan through)
    {
        if (_sealed) return;
        var target = (long)Math.Floor((through - _origin).TotalSeconds * _inputRate);
        var zeros = new byte[_align * Math.Max(1, _inputRate / 50)];
        while (_inputFrames < target)
        {
            var count = (int)Math.Min(zeros.Length / _align, target - _inputFrames);
            Append(zeros.AsSpan(0, count * _align));
        }
    }

    public void Append(ReadOnlySpan<byte> raw)
    {
        if (_sealed || raw.Length < _align) return;
        // simplification: bound pre-segmentation and retained speech to ten minutes at 16 kHz (as the Windows loopback).
        if (_pending.Count + raw.Length / _align * 16000L / _inputRate > 16000L * 600)
            throw new InvalidOperationException("System audio retained audio exceeded the ten minute limit.");
        raw = raw[..(raw.Length / _align * _align)];
        _inputFrames += raw.Length / _align;
        var decoded = new float[raw.Length / SampleDecoder.BytesPerSample(_encoding)];
        var count = SampleDecoder.Decode(raw, _encoding, decoded);
        var mono = new float[count / _channels];
        var frames = SampleDecoder.Downmix(decoded.AsSpan(0, count), _channels, mono);
        _resampler.Process(mono.AsSpan(0, frames), samples =>
        {
            foreach (var sample in samples)
            {
                _pending.Add(sample);
                _block[_blockCount++] = sample;
                if (_blockCount != _block.Length) continue;
                _blockCount = 0;
                CurrentLevel = Rms(_block);
                _activity = CurrentLevel >= _threshold ? CaptureActivity.Speech : CurrentLevel == 0 ? CaptureActivity.Silent : CaptureActivity.Idle;
                if (_segmenter is null) continue;
                if (_segmenter.Add(CurrentLevel) is { } cut)
                {
                    var countToCut = checked((int)(_segmentOrigin + cut.Block * _block.Length - _firstSample));
                    Deliver(countToCut, cut.Reason);
                }
                // Only advance idle progress after delivering ALL buffered quiet samples. Speech, including a short
                // utterance below MinSpeechBlocks, stays buffered and pins PendingStart until its actual cut.
                if (_pending.Count > 0 && _pending.All(s => Math.Abs(s) < _threshold))
                {
                    Deliver(_pending.Count, CutReason.Pause);
                    ResetSegmenter();
                }
            }
        });
    }

    private void ResetSegmenter()
    {
        _segmentOrigin = _firstSample;
        _segmenter = new SpeechSegmenter(_threshold);
        for (var i = 0; i + _block.Length <= _pending.Count; i += _block.Length)
            _segmenter.Add(Rms(_pending.GetRange(i, _block.Length)));
    }

    private void Deliver(int count, CutReason reason)
    {
        var samples = _pending.GetRange(0, count).ToArray();
        var offset = Start;
        _pending.RemoveRange(0, count);
        _firstSample += count;
        _lastStart = offset + TimeSpan.FromTicks(count * 625L);
        _part!(new CapturedAudio(samples, Peak(samples)), reason, offset);
    }

    public (CapturedAudio Part, TimeSpan Offset) Seal()
    {
        if (_sealed) return (CapturedAudio.Empty, Start);
        _sealed = true;
        CurrentLevel = 0;
        var result = (new CapturedAudio(_pending.ToArray(), Peak(_pending)), Start);
        _firstSample += _pending.Count;
        _pending.Clear();
        return result;
    }

    private static float Rms(IEnumerable<float> samples)
    {
        double sum = 0; var count = 0;
        foreach (var sample in samples) { sum += sample * sample; count++; }
        return count == 0 ? 0 : (float)Math.Sqrt(sum / count);
    }
    private static float Peak(IReadOnlyList<float> samples)
    {
        float peak = 0;
        for (var i = 0; i < samples.Count; i += CaptureBuffer.BlockSamples)
            peak = Math.Max(peak, Rms(samples.Skip(i).Take(CaptureBuffer.BlockSamples)));
        return peak;
    }
}
