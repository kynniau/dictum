using System.Diagnostics;
using Dictum.Audio;

namespace Dictum.Mac.Audio;

/// <summary>
/// What the system-audio capture has received since its last Start, for the caller to tell a silent meeting from refused
/// access. macOS gives no error when system-audio recording is not allowed (or when the process is not a bundled app whose
/// Info.plist has NSAudioCaptureUsageDescription): every call succeeds and every buffer is zeros (probe of 09/12/2026,
/// macOS 27.3). Zeros also arrive whenever nothing is playing, so <see cref="AudioSeen"/> false is a reason to ask, never proof.
/// </summary>
/// <param name="DeviceStarted">AudioDeviceStart returned 0 (false while Core Audio is still setting up, e.g. at the prompt).</param>
/// <param name="AudioSeen">At least one non-zero byte arrived.</param>
/// <param name="Buffers">IOProc calls so far.</param>
/// <param name="Listening">Session-clock time from Start to now, or to Stop once stopped.</param>
internal readonly record struct SystemAudioSignal(bool DeviceStarted, bool AudioSeen, long Buffers, TimeSpan Listening);

/// <summary>
/// The Meetings "Others" track on macOS: everything the Mac plays but Dictum's own sounds, through a Core Audio process tap
/// (a global stereo tap that excludes Dictum's own process) carried by a private aggregate device (<see cref="TapSession"/>). The Mac counterpart of
/// Dictum.Windows' LoopbackCapture, with the same contract (<see cref="ITimestampedCapture"/>): 16 kHz mono parts cut at
/// pauses, each stamped on the session clock; quiet blocks delivered so an idle track stays continuous; a gap in delivery
/// filled with silence from the clock; at most ten minutes retained; Stop returns the tail with its exact start.
///
/// Differences from Windows, each forced by Core Audio: the IOProc runs on a real-time thread, so it only copies into a
/// preallocated ring (<see cref="TapRing"/>) and a 100 ms pulse does the decoding, as the Windows pulse does for its packets;
/// the tap and aggregate are brought up on a background thread, because on first use macOS holds that work at its
/// permission prompt (3.2 s in the probe), and Start is called on the UI thread (TwoTrackMeetingSource.Start).
/// </summary>
internal sealed class ProcessTapCapture : ITimestampedCapture, IDisposable
{
    private readonly ILog _log;
    private readonly Func<IProcessTapNative> _native;
    private readonly Action<Action> _queue, _bringUp;
    private readonly Func<TimeSpan>? _now;
    private readonly object _sync = new(), _lifecycle = new();
    private TapSession? _session, _feeding, _latest;
    private Timer? _timer;
    private Stopwatch? _clock;
    private LoopbackAudioBuffer? _audio;
    private (double Threshold, Action<CapturedAudio, CutReason, TimeSpan> Part)? _segment;
    private TimeSpan _startedAt, _endedAt;
    private int _rate, _align;
    private long _generation;
    private bool _running, _failed, _anchored;
    private TimeSpan Now => _now?.Invoke() ?? _clock!.Elapsed;

    public event Action<Exception>? Failed;

    /// <summary>
    /// The capture, or null (with one Info line) before macOS 14.2, where AudioHardwareCreateProcessTap does not exist
    /// (AudioHardwareTapping.h:44, API_AVAILABLE(macos(14.2))): Meetings then records the microphone only, as it does today.
    /// </summary>
    public static ProcessTapCapture? TryCreate(ILog log) => TryCreate(log, () => OperatingSystem.IsMacOSVersionAtLeast(14, 2));

    internal static ProcessTapCapture? TryCreate(ILog log, Func<bool> tapsAvailable)
    {
        if (tapsAvailable()) return new ProcessTapCapture(log);
        log.Info("System audio capture needs macOS 14.2 or later (Core Audio process taps); meetings record the microphone only.");
        return null;
    }

    public ProcessTapCapture(ILog log) : this(log, () => new CoreAudioProcessTap()) { }

    /// <param name="native">Makes the native calls for one Start (a fake in tests).</param>
    /// <param name="now">The session clock; null uses the Stopwatch Start is given, and runs the 100 ms pulse on a timer.</param>
    /// <param name="queue">Runs failure cleanup off the failing thread (default: the thread pool).</param>
    /// <param name="bringUp">Runs <see cref="TapSession.Open"/> (default: a new background thread, since it can block for seconds).</param>
    internal ProcessTapCapture(ILog log, Func<IProcessTapNative> native, Func<TimeSpan>? now = null,
        Action<Action>? queue = null, Action<Action>? bringUp = null)
    {
        _log = log; _native = native; _now = now;
        _queue = queue ?? (work => ThreadPool.QueueUserWorkItem(_ => work()));
        _bringUp = bringUp ?? (work => new Thread(() => work()) { IsBackground = true, Name = "Dictum system audio start" }.Start());
    }

    public float CurrentLevel { get { lock (_sync) return _audio?.CurrentLevel ?? 0; } }

    /// <summary>The silent-denial signal for the latest Start (default before any). No UI string: the caller decides what to say.</summary>
    public SystemAudioSignal Signal
    {
        get
        {
            lock (_sync)
            {
                if (_latest is not { } session) return default;
                return new(session.Started, session.FirstNonZero is not null, session.Callbacks, (_running ? Now : _endedAt) - _startedAt);
            }
        }
    }

    /// <summary>The latest Start's native session (its format, aggregate UID and teardown result), for tests and logs.</summary>
    internal TapSession? LatestSession { get { lock (_sync) return _latest; } }

    public CaptureProgress Progress
    {
        get
        {
            lock (_sync)
            {
                // simplification: until the tap reports its format the watermark stays at Start, which holds the other track's
                // parts back while Core Audio sets up. Ceiling: the permission prompt's wait on first use. Applies only when both
                // tracks are timestamped (the Mac microphone is not, 09/12/2026). Retire if that hold shows in a meeting.
                if (_audio is null) return new(CaptureActivity.Silent, _clock is null ? TimeSpan.Zero : _startedAt);
                var progress = _audio.Progress;
                // As the Windows loopback: idle progress need not commit zeros that a later drain could cover. Buffered speech
                // still pins the watermark; leave a packet grace before advancing an empty track.
                if (_running && (_feeding?.Ring?.Available ?? 0) == 0 && progress.PendingStart >= _audio.End)
                {
                    var idle = Now - TimeSpan.FromMilliseconds(250);
                    if (idle > progress.PendingStart) return new(CaptureActivity.Silent, idle);
                }
                return progress;
            }
        }
    }

    /// <summary>The device setting is ignored: a global tap records every app's output whatever the output device.</summary>
    public void Start(string? deviceSetting, long keyDownStamp) => Start(deviceSetting, Stopwatch.StartNew());

    public void Start(string? deviceSetting, Stopwatch sessionClock)
    {
        lock (_lifecycle)
        {
            DisposeDevice();
            var generation = ++_generation;
            Func<TimeSpan> clock = _now ?? (() => sessionClock.Elapsed);
            var session = new TapSession(_native(), _log, clock);
            lock (_sync)
            {
                _clock = sessionClock;
                _startedAt = Now;
                _audio = null; _feeding = null; _segment = null;
                _failed = _anchored = false; _running = true;
                _session = _latest = session;
            }
            _bringUp(() => BringUp(generation, session));
            if (_now is null) _timer = new Timer(_ => Pulse(generation), null, 100, 100);
        }
    }

    private void BringUp(long generation, TapSession session)
    {
        CaptureFormat format;
        try
        {
            format = session.Open();
        }
        catch (Exception ex)
        {
            ReportFailure(generation, ex);
            return;
        }
        // A Stop or restart while Open ran has already cancelled the session: close it here, since that Stop could not.
        if (!session.MarkOpen())
        {
            session.Close();
            return;
        }
        lock (_sync)
        {
            if (generation != _generation || !_running || _failed) return;
            _rate = format.SampleRate;
            _align = session.Ring!.FrameBytes;
            _audio = new LoopbackAudioBuffer(format.Encoding, format.Channels, format.SampleRate, _align, _startedAt);
            _feeding = session;
            if (_segment is { } segment) _audio.SegmentAtPauses(segment.Threshold, segment.Part);
        }
        _log.Info($"System audio started: {format.SampleRate} Hz, {format.Channels} channels, {format.Encoding} (Core Audio process tap).");
    }

    /// <summary>Under <see cref="_sync"/>: moves what the ring holds into the track, as the Windows FlushPackets does for its packets.</summary>
    private void FlushPackets(TapSession session)
    {
        if (session != _feeding || _audio is null || session.Ring is not { Available: > 0 } ring) return;
        // The latest buffer's arrival is read before the ring, so a buffer landing in between only makes the start a
        // fraction of one IO cycle early, well inside the 250 ms gap threshold.
        var arrival = session.LastArrival;
        var (first, second) = ring.Peek();
        var bytes = first.Count + second.Count;
        var start = arrival - TimeSpan.FromSeconds(bytes / _align / (double)_rate);
        if (!_anchored)
        {
            _audio.Anchor(start);
            _anchored = true;
        }
        if (start - _audio.End > TimeSpan.FromMilliseconds(250)) _audio.FillSilence(start);
        _audio.Append(first);
        _audio.Append(second);
        ring.Advance(bytes);
    }

    internal void Pulse() => Pulse(_generation);

    private void Pulse(long generation)
    {
        try
        {
            lock (_lifecycle)
            {
                if (generation != _generation || _session is not { } session) return;
                if (session.Started) session.CheckHealth();
                lock (_sync)
                {
                    if (!_running || _failed) return;
                    if (_audio is null)
                    {
                        // simplification: a capture whose tap never came up (a permission prompt left unanswered) fails after
                        // ten minutes, the same bound as retained audio. Retire if testers report the prompt sitting that long.
                        if (Now - _startedAt > TimeSpan.FromMinutes(10)) throw new InvalidOperationException("System audio capture did not start within ten minutes.");
                        return;
                    }
                    FlushPackets(session);
                    var now = Now;
                    // simplification: fixed idle threshold and packet grace, as the Windows loopback. The tap delivers zeros
                    // while nothing plays (probe, 09/12/2026), so this fills only a stalled device; retire with the Windows one.
                    if (_anchored && session.Ring!.Available == 0 && now - _audio.End > TimeSpan.FromMilliseconds(500))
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
            if (generation != _generation || _failed || !_running) return;
            _failed = true;
        }
        _log.Error($"System audio stopped: {error.GetType().Name}: {error.Message}");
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
    {
        lock (_sync)
        {
            if (_segment is not null) return;
            _segment = (silenceThreshold, part);
            _audio?.SegmentAtPauses(silenceThreshold, part);
        }
    }

    public CapturedAudio Stop() => StopTimestamped().Part;

    public (CapturedAudio Part, TimeSpan Offset) StopTimestamped()
    {
        lock (_lifecycle)
        {
            var boundary = _clock is null ? TimeSpan.Zero : Now;
            var session = DisposeDevice();
            lock (_sync)
            {
                if (_audio is null && _clock is not null && !_failed && session is not null)
                {
                    // Stopped before the tap reported a format: the track is silence from Start to Stop. A 16 kHz mono Float32
                    // buffer passes the zeros through unresampled.
                    _audio = new LoopbackAudioBuffer(SampleEncoding.Float32, 1, MonoResampler.WhisperRate, sizeof(float), _startedAt);
                    if (_segment is { } segment) _audio.SegmentAtPauses(segment.Threshold, segment.Part);
                }
                if (_audio is not null && !_failed && session is not null)
                {
                    FlushPackets(session);
                    _audio.FillSilence(boundary);
                }
                return _audio?.Seal() ?? (CapturedAudio.Empty, TimeSpan.Zero);
            }
        }
    }

    /// <summary>
    /// Under <see cref="_lifecycle"/>: stops the pulse, cancels the session and, if it is open, closes it (Stop, then destroy
    /// the IOProc, the aggregate and the tap); a session still opening is closed by its bring-up thread when Open returns.
    /// Logs the one silent-denial warning. Returns the session it ended, for the caller to drain.
    /// </summary>
    private TapSession? DisposeDevice()
    {
        _timer?.Dispose(); _timer = null;
        var session = _session;
        if (session is null) return null;
        lock (_sync)
        {
            _running = false;
            _session = null;
            _endedAt = _clock is null ? _startedAt : Now;
        }
        if (session.Cancel()) session.Close();
        if (session.FirstNonZero is null)
        {
            // Log text only, never UI: the Meetings copy for this case is the owner's to approve.
            _log.Warn($"System audio: the capture ended after {(_endedAt - _startedAt).TotalSeconds:0.0} s and {session.Callbacks} buffers " +
                $"({(session.Started ? "device started" : "device never started")}) without one non-zero sample: nothing played, or macOS " +
                "did not allow system audio recording, which it reports as silence, not as an error.");
        }
        return session;
    }

    public void Dispose() { lock (_lifecycle) DisposeDevice(); }
}
