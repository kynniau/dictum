using System.Diagnostics;
using Dictum.Audio;
using Dictum.Core;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Dictum.Windows.Audio;

/// <summary>Default render endpoint, independent of the dictation microphone.</summary>
public sealed class LoopbackCapture : ITimestampedCapture, IDisposable
{
    private readonly ILog _log;
    private readonly Func<string?, ILoopbackCaptureSource> _factory;
    private readonly Action<Action> _queue;
    private readonly Func<TimeSpan>? _now;
    private readonly object _sync = new(), _lifecycle = new();
    private ILoopbackCaptureSource? _capture;
    private EventHandler<WaveInEventArgs>? _data;
    private EventHandler<StoppedEventArgs>? _stopped;
    private ManualResetEventSlim? _drained;
    private Timer? _timer;
    private Stopwatch? _clock;
    private LoopbackAudioBuffer? _audio;
    private readonly List<byte[]> _packets = new();
    private TimeSpan _lastArrival;
    private long _packetFrames;
    private int _rate, _align;
    private long _generation;
    private bool _running, _stopping, _failed, _recordingStarted, _anchored;
    private TimeSpan Now => _now?.Invoke() ?? _clock!.Elapsed;
    public event Action<Exception>? Failed;
    public float CurrentLevel { get { lock (_sync) return _audio?.CurrentLevel ?? 0; } }
    public CaptureProgress Progress
    {
        get
        {
            lock (_sync)
            {
                var progress = _audio?.Progress ?? new(CaptureActivity.Silent, TimeSpan.Zero);
                // Idle progress need not commit zeros that a later drain could cover. Buffered speech
                // still pins the watermark; leave a packet grace before advancing an empty track.
                if (_running && _packets.Count == 0 && _audio is not null && progress.PendingStart >= _audio.End)
                {
                    var idle = Now - TimeSpan.FromMilliseconds(250);
                    if (idle > progress.PendingStart) return new(CaptureActivity.Silent, idle);
                }
                return progress;
            }
        }
    }

    public LoopbackCapture(ILog log) : this(log, setting => new DefaultLoopbackSource(setting)) { }
    internal LoopbackCapture(ILog log, Func<string?, ILoopbackCaptureSource> factory,
        Func<TimeSpan>? now = null, Action<Action>? queue = null)
    {
        _log = log; _factory = factory; _now = now;
        _queue = queue ?? (work => ThreadPool.QueueUserWorkItem(_ => work()));
    }

    public void Start(string? deviceSetting, long keyDownStamp) => Start(deviceSetting, Stopwatch.StartNew());
    public void Start(string? deviceSetting, Stopwatch sessionClock)
    {
        lock (_lifecycle)
        {
            DisposeDevice();
            var generation = ++_generation;
            try
            {
                _capture = _factory(deviceSetting);
                var format = _capture.WaveFormat;
                _drained = new ManualResetEventSlim();
                lock (_sync)
                {
                    _clock = sessionClock;
                    _rate = format.SampleRate; _align = format.BlockAlign;
                    _audio = new LoopbackAudioBuffer(format, Now);
                    _packets.Clear(); _packetFrames = 0;
                    _failed = _stopping = _anchored = false; _running = true;
                }
                var drained = _drained;
                _data = (_, args) => OnData(generation, args);
                _stopped = (_, args) =>
                {
                    drained.Set();
                    lock (_sync)
                    {
                        if (generation != _generation) return;
                        if (args.Exception is { } error) ReportFailure(generation, error);
                        else if (!_stopping) ReportFailure(generation, new InvalidOperationException("The output capture stopped unexpectedly."));
                    }
                };
                _capture.DataAvailable += _data;
                _capture.RecordingStopped += _stopped;
                _capture.StartRecording();
                _recordingStarted = true;
                if (_now is null) _timer = new Timer(_ => Pulse(generation), null, 100, 100);
                _log.Info($"Loopback started: {format.SampleRate} Hz, {format.Channels} channels.");
            }
            catch { DisposeDevice(); throw; }
        }
    }

    private void OnData(long generation, WaveInEventArgs args)
    {
        try
        {
            lock (_sync)
            {
                if (generation != _generation || !_running || _failed) return;
                var frames = args.BytesRecorded / _align;
                if (frames == 0) return;
                var arrival = Now;
                if (_packets.Count != 0 && arrival - _lastArrival > TimeSpan.FromMilliseconds(250)) FlushPackets();
                // simplification: retain at most ten minutes before a consumer attaches or the pulse drains packets.
                if (_packetFrames + frames > _rate * 600L)
                    throw new InvalidOperationException("Loopback retained audio exceeded the ten minute limit.");
                _packets.Add(args.Buffer.AsSpan(0, frames * _align).ToArray());
                _packetFrames += frames;
                _lastArrival = arrival;
            }
        }
        catch (Exception ex) { ReportFailure(generation, ex); }
    }

    private void FlushPackets()
    {
        if (_packets.Count == 0) return;
        // NAudio supplies no QPC packet position. Batch packets before comparing the
        // clock with the sample-count end, so all packets in a wake-up cover their own time first.
        var start = _lastArrival - TimeSpan.FromSeconds(_packetFrames / (double)_rate);
        if (!_anchored)
        {
            _audio!.Anchor(start);
            _anchored = true;
        }
        if (start - _audio!.End > TimeSpan.FromMilliseconds(250)) _audio.FillSilence(start);
        foreach (var packet in _packets) _audio.Append(packet);
        _packets.Clear(); _packetFrames = 0;
    }

    internal void Pulse() => Pulse(_generation);
    private void Pulse(long generation)
    {
        try
        {
            lock (_lifecycle)
            {
                if (generation != _generation || _capture is null) return;
                _capture.CheckDevice();
                lock (_sync)
                {
                    if (!_running || _failed) return;
                    FlushPackets();
                    var now = Now;
                    // simplification: fixed idle threshold and packet grace; retire after device latency measurements.
                    // Known limit: a packet batch delayed longer than the 250 ms grace (for example a near-second stall under heavy
                    // load) lands after this synthesised silence, so its speech is kept but shifted later by the excess delay, and the
                    // track can run that much past Stop. Retire when the segmenter can cut pauses from the clock without zeros.
                    if (_anchored && _packets.Count == 0 && now - _audio!.End > TimeSpan.FromMilliseconds(500))
                        _audio.FillSilence(now - TimeSpan.FromMilliseconds(250));
                }
            }
        }
        catch (Exception ex) { ReportFailure(generation, ex); }
    }

    private void ReportFailure(long generation, Exception error)
    {
        lock (_sync)
        {
            if (generation != _generation || _failed) return;
            _failed = true;
        }
        _log.Error($"Loopback stopped: {error.GetType().Name}: {error.Message}");
        _queue(() =>
        {
            lock (_lifecycle)
            {
                if (generation != _generation) return;
                DisposeDevice();
                Failed?.Invoke(error);
            }
        });
    }

    public void SegmentAtPauses(double silenceThreshold, Action<CapturedAudio, CutReason> part) =>
        SegmentAtPauses(silenceThreshold, (audio, reason, _) => part(audio, reason));
    public void SegmentAtPauses(double silenceThreshold, Action<CapturedAudio, CutReason, TimeSpan> part)
    { lock (_sync) _audio?.SegmentAtPauses(silenceThreshold, part); }
    public CapturedAudio Stop() => StopTimestamped().Part;
    public (CapturedAudio Part, TimeSpan Offset) StopTimestamped()
    {
        lock (_lifecycle)
        {
            var boundary = _clock is null ? TimeSpan.Zero : Now;
            DisposeDevice();
            lock (_sync)
            {
                if (_audio is not null && !_failed)
                {
                    FlushPackets();
                    _audio.FillSilence(boundary);
                }
                return _audio?.Seal() ?? (CapturedAudio.Empty, TimeSpan.Zero);
            }
        }
    }

    private void DisposeDevice()
    {
        _timer?.Dispose(); _timer = null;
        var capture = _capture;
        if (capture is null) return;
        lock (_sync) _stopping = true;
        // StopRecording is asynchronous. DataAvailable remains attached and running until the last
        // packet and RecordingStopped, before we fill any missing tail at the saved stop boundary.
        try
        {
            capture.StopRecording();
            if (_recordingStarted && !_drained!.Wait(TimeSpan.FromSeconds(2)))
                _log.Error("Loopback drain timed out after 2 seconds waiting for RecordingStopped; detaching callbacks and filling the missing tail.");
        }
        finally
        {
            lock (_sync) _running = false;
            capture.DataAvailable -= _data;
            capture.RecordingStopped -= _stopped;
            _capture = null;
            _recordingStarted = false;
            capture.Dispose();
            // Keep the signal alive for a callback already in flight; it is collected with its session.
            _drained = null;
        }
    }
    public void Dispose() { lock (_lifecycle) DisposeDevice(); }
}

internal interface ILoopbackCaptureSource : IDisposable
{
    WaveFormat WaveFormat { get; }
    event EventHandler<WaveInEventArgs>? DataAvailable;
    event EventHandler<StoppedEventArgs>? RecordingStopped;
    void StartRecording();
    void StopRecording();
    void CheckDevice();
}

internal sealed class DefaultLoopbackSource : ILoopbackCaptureSource
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly MMDevice _device;
    private readonly WasapiLoopbackCapture _capture;
    private readonly bool _followDefault;
    public DefaultLoopbackSource(string? setting)
    {
        try
        {
            _followDefault = string.IsNullOrWhiteSpace(setting);
            _device = _followDefault ? _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia) : _enumerator.GetDevice(setting);
            try { _capture = new WasapiLoopbackCapture(_device); }
            catch { _device.Dispose(); throw; }
        }
        catch { _enumerator.Dispose(); throw; }
    }
    public WaveFormat WaveFormat => _capture.WaveFormat;
    public event EventHandler<WaveInEventArgs>? DataAvailable { add => _capture.DataAvailable += value; remove => _capture.DataAvailable -= value; }
    public event EventHandler<StoppedEventArgs>? RecordingStopped { add => _capture.RecordingStopped += value; remove => _capture.RecordingStopped -= value; }
    public void StartRecording() => _capture.StartRecording();
    public void StopRecording() => _capture.StopRecording();
    public void CheckDevice()
    {
        if (_followDefault)
        {
            using var current = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (current.ID != _device.ID) throw new InvalidOperationException("The default output device changed.");
        }
        if (_device.State != DeviceState.Active) throw new InvalidOperationException("The output device vanished or became unavailable.");
    }
    public void Dispose() { try { _capture.Dispose(); } finally { _device.Dispose(); _enumerator.Dispose(); } }
}
