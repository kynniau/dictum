using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Dictum.Mac.Interop;

namespace Dictum.Mac.Audio;

/// <summary>
/// The native calls a process-tap capture makes, one per Core Audio function, so the order, the error handling and the
/// teardown in <see cref="TapSession"/> are tested without Core Audio (ProcessTapCaptureTests). Each returns the OSStatus.
/// </summary>
internal interface IProcessTapNative
{
    /// <summary>kAudioHardwarePropertyTranslatePIDToProcessObject: <paramref name="processObject"/> is 0 (kAudioObjectUnknown)
    /// with status 0 when the PID has no Core Audio process object (AudioHardware.h:589-595).</summary>
    int TranslatePid(int pid, out uint processObject);
    /// <summary>CATapDescription (global stereo tap excluding the given process objects) then AudioHardwareCreateProcessTap.</summary>
    int CreateTap(IReadOnlyList<uint> excludedProcesses, out uint tap);
    /// <summary>kAudioTapPropertyUID.</summary>
    int ReadTapUid(uint tap, out string? uid);
    /// <summary>kAudioTapPropertyFormat.</summary>
    int ReadTapFormat(uint tap, out CoreAudio.StreamDescription format);
    /// <summary>AudioHardwareCreateAggregateDevice: private, not stacked, no sub-devices, the one tap with drift compensation.</summary>
    int CreateAggregate(string tapUid, string aggregateUid, out uint device);
    /// <summary>AudioDeviceCreateIOProcID with <see cref="TapSession.IOProc"/>; <paramref name="client"/> is the session's id.</summary>
    int CreateIOProc(uint device, nint client, out nint proc);
    int Start(uint device, nint proc);
    int Stop(uint device, nint proc);
    int DestroyIOProc(uint device, nint proc);
    int DestroyAggregate(uint device);
    int DestroyTap(uint tap);
    /// <summary>kAudioDevicePropertyDeviceIsAlive on the aggregate.</summary>
    int IsAlive(uint device, out bool alive);
}

/// <summary>
/// One start of the system-audio capture: brings the tap, the aggregate device and the IOProc up in order, tears down what
/// it made in reverse on any failure, and receives the IOProc's buffers into a <see cref="TapRing"/>.
///
/// The IOProc runs on Core Audio's real-time thread (CA_REALTIME_API, AudioHardware.h:793). <see cref="Receive"/> takes no
/// lock, allocates nothing and logs nothing: it copies whole frames into the preallocated ring and updates a few counters
/// with Volatile/Interlocked. The IOProc finds its session by number in <see cref="Sessions"/> (as AudioQueueCapture does),
/// so a callback that arrives after <see cref="Close"/> finds nothing and returns.
/// </summary>
internal sealed class TapSession
{
    /// <summary>The prefix of every aggregate device UID this capture makes: CaptureDevices hides devices with it from the
    /// microphone list, and the real-audio test looks for leftovers by it.</summary>
    internal const string AggregateUidPrefix = "au.kynni.dictum.systemaudio.";

    private static readonly ConcurrentDictionary<nint, TapSession> Sessions = new();
    private static long _nextId;

    private readonly IProcessTapNative _native;
    private readonly ILog _log;
    private readonly Func<TimeSpan> _now;
    private readonly int _ringSeconds;
    private uint _tap, _device;
    private nint _proc;
    private bool _tapMade, _deviceMade, _procMade, _started;
    private int _closed;

    // Written by the IOProc (single producer); read by the capture's pulse and by Signal.
    private long _callbacks, _emptyCallbacks, _lastArrivalTicks, _heardTicks = -1;
    private int _overflow, _badLayout;

    public TapSession(IProcessTapNative native, ILog log, Func<TimeSpan> now, int ringSeconds = DefaultRingSeconds)
    {
        _native = native; _log = log; _now = now; _ringSeconds = ringSeconds;
        Id = (nint)Interlocked.Increment(ref _nextId);
    }

    /// <summary>
    /// simplification: the ring holds four seconds of audio between the IOProc and the 100 ms pulse that drains it. Ceiling: a
    /// pulse delayed by more than about four seconds (a stalled thread pool) fails the capture with "fell behind" instead of
    /// losing audio silently. Trigger to retire: that failure in a log; then grow the ring or drain on a dedicated thread.
    /// </summary>
    internal const int DefaultRingSeconds = 4;

    public nint Id { get; }
    public CaptureFormat? Format { get; private set; }
    public TapRing? Ring { get; private set; }
    public string? AggregateUid { get; private set; }
    public long Callbacks => Interlocked.Read(ref _callbacks);
    public long EmptyCallbacks => Interlocked.Read(ref _emptyCallbacks);
    /// <summary>When the latest buffer arrived, on the session clock, or zero before the first. Stored before that buffer is
    /// published to the ring (<see cref="Receive"/>), so a reader that reads the ring first never sees an older arrival.</summary>
    public TimeSpan LastArrival => TimeSpan.FromTicks(Volatile.Read(ref _lastArrivalTicks));
    /// <summary>When the first non-zero byte arrived, on the session clock; null while every buffer has been zeros.</summary>
    public TimeSpan? FirstNonZero => Volatile.Read(ref _heardTicks) is var t and >= 0 ? TimeSpan.FromTicks(t) : null;
    /// <summary>True once the device has been started (AudioDeviceStart returned 0).</summary>
    public bool Started => Volatile.Read(ref _started);

    private int _state; // 0 opening, 1 open, 2 cancelled

    /// <summary>The bring-up thread, after <see cref="Open"/> succeeded: false when a Stop cancelled the session meanwhile, and
    /// the bring-up thread must then <see cref="Close"/> it itself.</summary>
    public bool MarkOpen() => Interlocked.CompareExchange(ref _state, 1, 0) == 0;

    /// <summary>The stopping thread: true when the session is open, and the caller must then <see cref="Close"/> it.</summary>
    public bool Cancel() => Interlocked.Exchange(ref _state, 2) == 1;

    /// <summary>
    /// Creates the tap, reads its UID and format, creates the private aggregate device around it, registers and starts the
    /// IOProc. Blocks for as long as Core Audio does (the first run's permission prompt held AudioDeviceCreateIOProcID for
    /// about 3.2 s in the probe of 09/12/2026), so never call it on the UI thread. On any failure it logs the call and its
    /// OSStatus, tears down what it made in reverse order and throws <see cref="CoreAudioException"/> (or
    /// <see cref="NotSupportedException"/> for a format the decoder cannot read).
    /// </summary>
    public CaptureFormat Open()
    {
        Sessions[Id] = this;
        try
        {
            Check(_native.CreateTap(OwnProcessExcluded(), out _tap), "AudioHardwareCreateProcessTap");
            _tapMade = true;
            Check(_native.ReadTapUid(_tap, out var tapUid), "kAudioTapPropertyUID");
            if (string.IsNullOrEmpty(tapUid)) throw Fail("kAudioTapPropertyUID", "returned no UID");
            Check(_native.ReadTapFormat(_tap, out var description), "kAudioTapPropertyFormat");
            var format = QueueFormat.Decode(description);
            AggregateUid = AggregateUidPrefix + Guid.NewGuid().ToString("N");
            Check(_native.CreateAggregate(tapUid, AggregateUid, out _device), "AudioHardwareCreateAggregateDevice");
            _deviceMade = true;
            Format = format;
            Ring = new TapRing(SampleBytes(format) * format.SampleRate * _ringSeconds, SampleBytes(format));
            Check(_native.CreateIOProc(_device, Id, out _proc), "AudioDeviceCreateIOProcID");
            _procMade = true;
            Check(_native.Start(_device, _proc), "AudioDeviceStart");
            Volatile.Write(ref _started, true);
            return format;
        }
        catch (Exception ex)
        {
            if (ex is NotSupportedException) _log.Error($"System audio: the tap's format cannot be read: {ex.Message}");
            else if (ex is not CoreAudioException) _log.Error($"System audio: start failed: {ex.GetType().Name}: {ex.Message}");
            Close();
            throw;
        }
    }

    /// <summary>
    /// Dictum's own Core Audio process object, so its own sounds (the start and stop cues, which NSSound plays in this process)
    /// stay out of the Others track. Asking Core Audio for it makes this process a Core Audio client, so it normally exists by
    /// now (a run on macOS 27.3, 10/12/2026: a fresh process's own PID translated to a process object on the first call; a
    /// process that had never used audio translated to 0). If it does not (0, or an error status), the tap excludes nothing
    /// and the capture still starts: losing the meeting's audio would be worse than hearing Dictum's own cue in it.
    /// </summary>
    private IReadOnlyList<uint> OwnProcessExcluded()
    {
        var status = _native.TranslatePid(Environment.ProcessId, out var own);
        if (status == 0 && own != 0) return [own];
        _log.Info($"System audio: Dictum's own process has no Core Audio process object " +
            $"({(status != 0 ? $"OSStatus {CoreAudio.Describe(status)}" : "kAudioObjectUnknown")}); the tap excludes no process, so Dictum's own sounds can be recorded.");
        return [];
    }

    private static int SampleBytes(CaptureFormat format) => Dictum.Audio.SampleDecoder.BytesPerSample(format.Encoding) * Math.Max(1, format.Channels);

    private void Check(int status, string call)
    {
        if (status != 0) throw Fail(call, $"OSStatus {CoreAudio.Describe(status)}");
    }

    private CoreAudioException Fail(string call, string what)
    {
        _log.Error($"System audio: {call} failed: {what}.");
        return new CoreAudioException($"{call} failed: {what}.");
    }

    /// <summary>
    /// Tears down in the reverse of <see cref="Open"/>: AudioDeviceStop, AudioDeviceDestroyIOProcID,
    /// AudioHardwareDestroyAggregateDevice, AudioHardwareDestroyProcessTap, each only if it was made. A non-zero status is
    /// logged with the call's name and the rest still run. Idempotent; safe from any thread but the IOProc's.
    /// </summary>
    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0) return;
        try
        {
            if (_started) Teardown(_native.Stop(_device, _proc), "AudioDeviceStop");
            if (_procMade) Teardown(_native.DestroyIOProc(_device, _proc), "AudioDeviceDestroyIOProcID");
            if (_deviceMade) Teardown(_native.DestroyAggregate(_device), "AudioHardwareDestroyAggregateDevice");
            if (_tapMade) Teardown(_native.DestroyTap(_tap), "AudioHardwareDestroyProcessTap");
        }
        finally
        {
            Sessions.TryRemove(Id, out _);
        }
    }

    /// <summary>True when every teardown call returned 0 (or none was needed). Read after <see cref="Close"/>.</summary>
    public bool TeardownClean { get; private set; } = true;

    private void Teardown(int status, string call)
    {
        if (status == 0) return;
        TeardownClean = false;
        _log.Warn($"System audio: {call} failed during teardown: OSStatus {CoreAudio.Describe(status)}.");
    }

    /// <summary>Throws when the IOProc saw a problem or the device died; called by the capture's pulse, never by the IOProc.</summary>
    public void CheckHealth()
    {
        if (Volatile.Read(ref _overflow) != 0)
            throw new InvalidOperationException($"System audio capture fell behind: more than {_ringSeconds} s of audio waited to be read.");
        if (Volatile.Read(ref _badLayout) != 0)
            throw new InvalidOperationException("System audio arrived in a buffer layout other than the tap's format.");
        if (_deviceMade && _native.IsAlive(_device, out var alive) == 0 && !alive)
            throw new InvalidOperationException("The system audio device stopped.");
    }

    /// <summary>
    /// The IOProc's work for one buffer list (also called directly by tests). Real-time safe: no lock, no allocation, no log.
    /// A list with no buffer or no data (a disabled stream, AudioHardware.h:756-758) is counted and skipped. Any other layout
    /// than one interleaved buffer of the tap's channel count is flagged for <see cref="CheckHealth"/>, never guessed at.
    /// </summary>
    public void Receive(int buffers, int channels, bool hasData, ReadOnlySpan<byte> data)
    {
        Interlocked.Increment(ref _callbacks);
        if (buffers == 0 || !hasData || data.IsEmpty)
        {
            Interlocked.Increment(ref _emptyCallbacks);
            return;
        }
        var ring = Ring;
        var format = Format;
        if (ring is null || format is null) return;
        if (buffers != 1 || channels != format.Channels)
        {
            Volatile.Write(ref _badLayout, 1);
            return;
        }
        var whole = data[..(data.Length / ring.FrameBytes * ring.FrameBytes)];
        if (whole.IsEmpty) return;
        var arrival = _now().Ticks;
        if (Volatile.Read(ref _heardTicks) < 0 && !IsAllZero(whole)) Volatile.Write(ref _heardTicks, arrival);
        // The arrival first, then the data. TryWrite publishes the data with a release store of the ring's write count, so
        // this earlier store is visible to any reader whose acquire load (Peek) sees that count: the pulse, which reads the
        // ring before LastArrival, can never see a buffer without its arrival (with the stores the other way round it could,
        // and for the first buffer that placed the track at Start instead of at the buffer's arrival). The reader can instead
        // see the arrival of a buffer still being copied, newer than the data it peeked by the gap between two callbacks (one
        // IO cycle while the device runs normally), and then places that batch late by that gap. On an overflow the arrival
        // has moved without data, and the capture fails.
        Volatile.Write(ref _lastArrivalTicks, arrival);
        if (!ring.TryWrite(whole)) Volatile.Write(ref _overflow, 1);
    }

    /// <summary>
    /// True when every byte is zero. A sample whose bytes are all zero is zero in every PCM encoding; a negative-zero float
    /// (sign bit only) counts as non-zero here, which can only make the silent-denial signal say "audio seen" a little early.
    /// </summary>
    internal static bool IsAllZero(ReadOnlySpan<byte> data) => data.IndexOfAnyExcept((byte)0) < 0;

    /// <summary>The AudioDeviceIOProc registered for every session (its client data is the session's id).</summary>
    public static unsafe nint IOProc
    {
        get
        {
            delegate* unmanaged<uint, CoreAudio.TimeStamp*, CoreAudioTaps.AudioBufferList*, CoreAudio.TimeStamp*, CoreAudioTaps.AudioBufferList*, CoreAudio.TimeStamp*, nint, int> proc = &OnIO;
            return (nint)proc;
        }
    }

    /// <summary>
    /// Hands one buffer list to the session registered under <paramref name="client"/>; false when there is none (a callback
    /// after <see cref="Close"/>). The IOProc's only path into managed state; tests call it the same way.
    /// </summary>
    internal static bool Dispatch(nint client, int buffers, int channels, bool hasData, ReadOnlySpan<byte> data)
    {
        if (!Sessions.TryGetValue(client, out var session)) return false;
        session.Receive(buffers, channels, hasData, data);
        return true;
    }

    [UnmanagedCallersOnly]
    private static unsafe int OnIO(uint device, CoreAudio.TimeStamp* now, CoreAudioTaps.AudioBufferList* input, CoreAudio.TimeStamp* inputTime,
        CoreAudioTaps.AudioBufferList* output, CoreAudio.TimeStamp* outputTime, nint client)
    {
        try
        {
            if (input is null) Dispatch(client, 0, 0, false, default);
            else
            {
                var first = input->First;
                var hasData = input->NumberBuffers > 0 && first.Data != 0;
                Dispatch(client, (int)input->NumberBuffers, (int)first.NumberChannels, hasData,
                    hasData ? new ReadOnlySpan<byte>((void*)first.Data, (int)first.DataByteSize) : default);
            }
        }
        catch
        {
            // Never unwind into Core Audio's real-time thread.
        }
        return 0; // AudioHardware.h:784: "currently unused and should always be 0"
    }
}

/// <summary>
/// A single-producer, single-consumer byte ring: the IOProc writes whole frames, the capture's pulse reads them. Both counters
/// only grow; each side writes only its own (Volatile), so neither takes a lock. Capacity is a whole number of frames, so a
/// read split at the wrap point still splits on a frame boundary.
/// </summary>
internal sealed class TapRing
{
    private readonly byte[] _data;
    private long _written, _read;

    /// <summary>Tests only: runs on the producer's thread right after a write is published, to run the consumer at that
    /// point of the producer's work deterministically. Null in production (one null check on the real-time thread).</summary>
    internal Action? AfterPublish;

    public TapRing(int capacity, int frameBytes)
    {
        FrameBytes = Math.Max(1, frameBytes);
        _data = new byte[Math.Max(FrameBytes, capacity / FrameBytes * FrameBytes)];
    }

    public int FrameBytes { get; }
    public int Capacity => _data.Length;
    public int Available => (int)(Volatile.Read(ref _written) - Volatile.Read(ref _read));

    /// <summary>Producer only. Copies all of <paramref name="source"/> or nothing (false when it does not fit).</summary>
    public bool TryWrite(ReadOnlySpan<byte> source)
    {
        var written = _written;
        if (source.Length > _data.Length - (int)(written - Volatile.Read(ref _read))) return false;
        var at = (int)(written % _data.Length);
        var first = Math.Min(source.Length, _data.Length - at);
        source[..first].CopyTo(_data.AsSpan(at));
        source[first..].CopyTo(_data);
        Volatile.Write(ref _written, written + source.Length);
        AfterPublish?.Invoke();
        return true;
    }

    /// <summary>Consumer only. What is readable now, as at most two segments in order; <see cref="Advance"/> frees them.</summary>
    public (ArraySegment<byte> First, ArraySegment<byte> Second) Peek()
    {
        var read = _read;
        var count = (int)(Volatile.Read(ref _written) - read);
        var at = (int)(read % _data.Length);
        var first = Math.Min(count, _data.Length - at);
        return (new ArraySegment<byte>(_data, at, first), new ArraySegment<byte>(_data, 0, count - first));
    }

    /// <summary>Consumer only.</summary>
    public void Advance(int count) => Volatile.Write(ref _read, _read + count);
}

/// <summary>The real Core Audio calls (macOS 14.2 and later). Each method is one call and returns its OSStatus.</summary>
internal sealed unsafe class CoreAudioProcessTap : IProcessTapNative
{
    /// <summary>The tap's and the aggregate's name: private objects (only this process sees them), never shown to the user.</summary>
    private const string InternalName = "Dictum system audio";

    public int TranslatePid(int pid, out uint processObject)
    {
        var address = new CoreAudio.PropertyAddress(CoreAudioTaps.TranslatePidToProcessObject, CoreAudio.ScopeGlobal, CoreAudio.ElementMain);
        uint value = 0, size = sizeof(uint);
        var status = CoreAudio.GetPropertyData(CoreAudio.SystemObject, address, sizeof(int), (nint)(&pid), ref size, &value);
        processObject = status == 0 ? value : 0;
        return status;
    }

    public int CreateTap(IReadOnlyList<uint> excludedProcesses, out uint tap)
    {
        using var pool = ObjC.AutoreleasePool.Begin();
        var description = CoreAudioTaps.NewGlobalTapDescription(InternalName, excludedProcesses);
        try
        {
            return CoreAudioTaps.CreateProcessTap(description, out tap);
        }
        finally
        {
            ObjC.Release(description);
        }
    }

    public int ReadTapUid(uint tap, out string? uid)
    {
        uid = null;
        var address = new CoreAudio.PropertyAddress(CoreAudioTaps.TapUID, CoreAudio.ScopeGlobal, CoreAudio.ElementMain);
        nint cf = 0;
        var size = (uint)sizeof(nint);
        var status = CoreAudio.GetPropertyData(tap, address, 0, 0, ref size, &cf);
        if (status != 0 || cf == 0) return status;
        try
        {
            uid = CF.ToString(cf);
        }
        finally
        {
            CF.Release(cf); // AudioHardware.h:2008-2009: "The caller is responsible for releasing the returned CFObject."
        }
        return 0;
    }

    public int ReadTapFormat(uint tap, out CoreAudio.StreamDescription format)
    {
        var address = new CoreAudio.PropertyAddress(CoreAudioTaps.TapFormat, CoreAudio.ScopeGlobal, CoreAudio.ElementMain);
        CoreAudio.StreamDescription value = default;
        var size = (uint)sizeof(CoreAudio.StreamDescription);
        var status = CoreAudio.GetPropertyData(tap, address, 0, 0, ref size, &value);
        format = value;
        return status;
    }

    /// <summary>
    /// The aggregate device's description as key/value pairs, before <see cref="CreateAggregate"/> turns them into Core
    /// Foundation objects (a string becomes a CFString, an int a CFNumber, a list of descriptions a CFArray of CFDictionary):
    /// private, not stacked, no sub-devices, the one tap with drift compensation, not started with the tap.
    /// </summary>
    internal static IReadOnlyList<(string Key, object Value)> AggregateDescription(string tapUid, string aggregateUid) =>
    [
        (CoreAudioTaps.AggregateName, InternalName),
        (CoreAudioTaps.AggregateUid, aggregateUid),
        (CoreAudioTaps.AggregateIsPrivate, 1),
        (CoreAudioTaps.AggregateIsStacked, 0),
        (CoreAudioTaps.AggregateTapAutoStart, 0),
        (CoreAudioTaps.AggregateTapList, new[] { new (string, object)[] { (CoreAudioTaps.SubTapUid, tapUid), (CoreAudioTaps.SubTapDriftCompensation, 1) } }),
    ];

    public int CreateAggregate(string tapUid, string aggregateUid, out uint device)
    {
        var owned = new List<nint>();
        try
        {
            return CoreAudioTaps.CreateAggregateDevice(ToCF(AggregateDescription(tapUid, aggregateUid), owned), out device);
        }
        finally
        {
            foreach (var cf in owned) if (cf != 0) CF.Release(cf);
        }
    }

    /// <summary>One value of <see cref="AggregateDescription"/> as a new CF object, added to <paramref name="owned"/> for release.</summary>
    private static nint ToCF(object value, List<nint> owned)
    {
        var cf = value switch
        {
            string text => CF.String(text),
            int number => CF.NumberInt32(number),
            IReadOnlyList<(string Key, object Value)> pairs => CF.DictionaryOf([.. pairs.Select(p => (ToCF(p.Key, owned), ToCF(p.Value, owned)))]),
            IReadOnlyList<IReadOnlyList<(string Key, object Value)>> list => CF.ArrayOf([.. list.Select(d => ToCF(d, owned))]),
            _ => throw new ArgumentException($"No Core Foundation form for {value.GetType().Name}.", nameof(value)),
        };
        owned.Add(cf);
        return cf;
    }

    public int CreateIOProc(uint device, nint client, out nint proc) => CoreAudioTaps.CreateIOProcID(device, TapSession.IOProc, client, out proc);
    public int Start(uint device, nint proc) => CoreAudioTaps.DeviceStart(device, proc);
    public int Stop(uint device, nint proc) => CoreAudioTaps.DeviceStop(device, proc);
    public int DestroyIOProc(uint device, nint proc) => CoreAudioTaps.DestroyIOProcID(device, proc);
    public int DestroyAggregate(uint device) => CoreAudioTaps.DestroyAggregateDevice(device);
    public int DestroyTap(uint tap) => CoreAudioTaps.DestroyProcessTap(tap);

    public int IsAlive(uint device, out bool alive)
    {
        var address = new CoreAudio.PropertyAddress(CoreAudioTaps.DeviceIsAlive, CoreAudio.ScopeGlobal, CoreAudio.ElementMain);
        uint value = 0, size = sizeof(uint);
        var status = CoreAudio.GetPropertyData(device, address, 0, 0, ref size, &value);
        alive = value != 0;
        return status;
    }
}
