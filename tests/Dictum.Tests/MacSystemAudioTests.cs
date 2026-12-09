using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Dictum.Audio;
using Dictum.Core;
using Dictum.Mac.Audio;
using Dictum.Mac.Interop;

namespace Dictum.Tests;

/// <summary>
/// Dictum for macOS, system audio for the Meetings "Others" track (ProcessTapCapture, a Core Audio process tap). Bring-up
/// order, teardown on every failing step, format handling, timestamps, the ring, the silent-denial signal and stop/restart
/// safety run through the IProcessTapNative seam on every OS. One real capture runs only on a Mac with DICTUM_AUDIO_TESTS=1.
/// </summary>
public class MacSystemAudioTests(ITestOutputHelper output)
{
    private static readonly string[] BringUp =
        ["CreateTap", "ReadTapUid", "ReadTapFormat", "CreateAggregate", "CreateIOProc", "Start"];
    private static readonly string[] Teardown = ["Stop", "DestroyIOProc", "DestroyAggregate", "DestroyTap"];

    private static ProcessTapCapture Capture(FakeTap tap, Func<TimeSpan> now, ILog? log = null, Action<Action>? queue = null, Action<Action>? bringUp = null) =>
        new(log ?? new RecordingLog(), () => tap, now, queue ?? (work => work()), bringUp ?? (work => work()));

    // ---- Availability ----

    [Fact]
    public void Before_macOS_14_2_there_is_no_capture_and_one_info_line_says_why()
    {
        var log = new RecordingLog();
        Assert.Null(ProcessTapCapture.TryCreate(log, () => false));
        var (level, message) = Assert.Single(log.Lines);
        Assert.Equal(LogLevel.Info, level);
        Assert.Contains("macOS 14.2", message, StringComparison.Ordinal);
        using var capture = ProcessTapCapture.TryCreate(new RecordingLog(), () => true);
        Assert.IsAssignableFrom<ITimestampedCapture>(capture);
    }

    // ---- Bring-up and teardown order ----

    // ---- Dictum's own sounds stay out of the Others track ----

    [Fact]
    public void The_tap_excludes_Dictums_own_process_object()
    {
        var tap = new FakeTap { OwnProcess = 164 };
        var log = new RecordingLog();
        using var capture = Capture(tap, () => TimeSpan.Zero, log);
        capture.Start(null, new Stopwatch());
        Assert.Equal(Environment.ProcessId, tap.TranslatedPid);
        Assert.Equal([164u], tap.Excluded!);
        Assert.DoesNotContain(log.Lines, l => l.Message.Contains("excludes no process", StringComparison.Ordinal));
        capture.Stop();
    }

    /// <param name="status">The translation's OSStatus ('!obj', kAudioHardwareBadObjectError, AudioHardwareBase.h:160, for an error).</param>
    [Theory]
    [InlineData(0)]
    [InlineData(0x216F626A)]
    public void Without_an_own_process_object_the_tap_excludes_nothing_and_still_starts(int status)
    {
        var tap = new FakeTap { OwnProcess = 0, TranslateStatus = status };
        var log = new RecordingLog();
        using var capture = Capture(tap, () => TimeSpan.Zero, log);
        capture.Start(null, new Stopwatch());
        Assert.Empty(tap.Excluded!);
        Assert.Equal(BringUp, tap.Calls);
        Assert.True(capture.Signal.DeviceStarted);
        var (level, message) = Assert.Single(log.Lines, l => l.Message.Contains("excludes no process", StringComparison.Ordinal));
        Assert.Equal(LogLevel.Info, level);
        Assert.DoesNotContain(log.Lines, l => l.Level == LogLevel.Error);
        capture.Stop();
        Assert.Equal([.. BringUp, .. Teardown], tap.Calls);
    }

    [Fact]
    public void Start_brings_the_tap_up_in_order_and_stop_tears_it_down_in_reverse()
    {
        var tap = new FakeTap();
        var now = TimeSpan.Zero;
        using var capture = Capture(tap, () => now);
        capture.Start(null, new Stopwatch());
        Assert.Equal(BringUp, tap.Calls);
        Assert.True(capture.Signal.DeviceStarted);
        capture.Stop();
        Assert.Equal([.. BringUp, .. Teardown], tap.Calls);
        Assert.True(capture.LatestSession!.TeardownClean);
        Assert.StartsWith(TapSession.AggregateUidPrefix, tap.AggregateUid, StringComparison.Ordinal);
    }

    public static TheoryData<string, string, string[]> FailingSteps => new()
    {
        { "CreateTap", "AudioHardwareCreateProcessTap", [] },
        { "ReadTapUid", "kAudioTapPropertyUID", ["DestroyTap"] },
        { "ReadTapFormat", "kAudioTapPropertyFormat", ["DestroyTap"] },
        { "CreateAggregate", "AudioHardwareCreateAggregateDevice", ["DestroyTap"] },
        { "CreateIOProc", "AudioDeviceCreateIOProcID", ["DestroyAggregate", "DestroyTap"] },
        { "Start", "AudioDeviceStart", ["DestroyIOProc", "DestroyAggregate", "DestroyTap"] },
    };

    [Theory]
    [MemberData(nameof(FailingSteps))]
    public void A_failing_step_is_logged_by_name_and_only_what_was_made_is_torn_down_in_reverse(string step, string call, string[] teardown)
    {
        var tap = new FakeTap();
        tap.Fail[step] = 0x21646576; // '!dev', kAudioHardwareBadDeviceError's code, as Core Audio's tools print it
        var log = new RecordingLog();
        var failures = new List<Exception>();
        using var capture = Capture(tap, () => TimeSpan.Zero, log);
        capture.Failed += failures.Add;
        capture.Start(null, new Stopwatch());
        var made = BringUp.TakeWhile(s => s != step).Append(step);
        Assert.Equal([.. made, .. teardown], tap.Calls);
        var error = Assert.Single(log.Lines, l => l.Level == LogLevel.Error && l.Message.StartsWith($"System audio: {call} failed", StringComparison.Ordinal));
        Assert.Contains("'!dev'", error.Message, StringComparison.Ordinal);
        Assert.IsType<CoreAudioException>(Assert.Single(failures));
        Assert.False(capture.Signal.DeviceStarted);
        // Nothing is torn down twice, and a stop after the failure makes no native call.
        capture.Stop();
        capture.Dispose();
        Assert.Equal([.. made, .. teardown], tap.Calls);
    }

    [Fact]
    public void A_tap_without_a_uid_is_a_failure_and_the_tap_is_destroyed()
    {
        var tap = new FakeTap { Uid = null };
        var failures = new List<Exception>();
        using var capture = Capture(tap, () => TimeSpan.Zero);
        capture.Failed += failures.Add;
        capture.Start(null, new Stopwatch());
        Assert.Equal(["CreateTap", "ReadTapUid", "DestroyTap"], tap.Calls);
        Assert.Single(failures);
    }

    public static TheoryData<string> UnreadableFormats => new() { "non-interleaved", "big-endian", "not-lpcm", "unsigned-8-bit" };

    [Theory]
    [MemberData(nameof(UnreadableFormats))]
    public void A_format_the_decoder_cannot_read_is_refused_and_the_tap_is_destroyed(string kind)
    {
        var format = QueueFormat.Float(48000, 2);
        switch (kind)
        {
            case "non-interleaved": format.FormatFlags |= CoreAudio.FlagIsNonInterleaved; format.BytesPerFrame = format.BytesPerPacket = 4; break;
            case "big-endian": format.FormatFlags |= CoreAudio.FlagIsBigEndian; break;
            case "not-lpcm": format.FormatID = CoreAudio.FourCC("aac "); break;
            default: format.FormatFlags = CoreAudio.FlagIsPacked; format.BitsPerChannel = 8; format.BytesPerFrame = format.BytesPerPacket = 2; break;
        }
        var tap = new FakeTap { Format = format };
        var log = new RecordingLog();
        var failures = new List<Exception>();
        using var capture = Capture(tap, () => TimeSpan.Zero, log);
        capture.Failed += failures.Add;
        capture.Start(null, new Stopwatch());
        Assert.Equal(["CreateTap", "ReadTapUid", "ReadTapFormat", "DestroyTap"], tap.Calls);
        Assert.IsType<NotSupportedException>(Assert.Single(failures));
        Assert.Contains(log.Lines, l => l.Level == LogLevel.Error && l.Message.Contains("format", StringComparison.Ordinal));
    }

    [Fact]
    public void Teardown_errors_are_logged_by_name_and_every_later_step_still_runs()
    {
        var tap = new FakeTap();
        foreach (var step in Teardown) tap.Fail[step] = -50; // paramErr
        var log = new RecordingLog();
        using var capture = Capture(tap, () => TimeSpan.Zero, log);
        capture.Start(null, new Stopwatch());
        capture.Stop();
        Assert.Equal([.. BringUp, .. Teardown], tap.Calls);
        Assert.False(capture.LatestSession!.TeardownClean);
        foreach (var call in new[] { "AudioDeviceStop", "AudioDeviceDestroyIOProcID", "AudioHardwareDestroyAggregateDevice", "AudioHardwareDestroyProcessTap" })
            Assert.Contains(log.Lines, l => l.Level == LogLevel.Warning && l.Message.Contains(call + " failed during teardown: OSStatus -50", StringComparison.Ordinal));
    }

    // ---- Format conversion and timestamps ----

    [Fact]
    public void Stereo_48k_float_is_decoded_downmixed_and_resampled_exactly_as_the_microphone_path_and_anchored_at_its_arrival()
    {
        var tap = new FakeTap();
        var now = TimeSpan.Zero;
        using var capture = Capture(tap, () => now);
        capture.Start(null, new Stopwatch());
        var raw = Sine(48000, 2);
        now = TimeSpan.FromSeconds(1.5); // one second of audio that finished arriving at 1.5 s started at 0.5 s
        tap.Emit(raw, 2);
        capture.Pulse();
        var audio = capture.StopTimestamped();
        var expected = new CaptureBuffer(SampleEncoding.Float32, 2, 48000);
        expected.Append(raw);
        Assert.Equal(expected.Seal().Samples, audio.Part.Samples);
        Assert.InRange(audio.Part.Samples.Length, 15950, 16000);
        Assert.Equal(TimeSpan.FromSeconds(.5), audio.Offset);
    }

    [Fact]
    public void Sixteen_bit_integer_taps_are_read_too()
    {
        var format = QueueFormat.Float(16000, 1);
        format.FormatFlags = CoreAudio.FlagIsSignedInteger | CoreAudio.FlagIsPacked;
        format.BitsPerChannel = 16; format.BytesPerFrame = format.BytesPerPacket = 2;
        var tap = new FakeTap { Format = format };
        var now = TimeSpan.Zero;
        using var capture = Capture(tap, () => now);
        capture.Start(null, new Stopwatch());
        var raw = new byte[320 * 2];
        for (var i = 0; i < 320; i++) BitConverter.TryWriteBytes(raw.AsSpan(i * 2), (short)8192);
        now = TimeSpan.FromMilliseconds(20);
        tap.Emit(raw, 1);
        capture.Pulse();
        var audio = capture.StopTimestamped();
        Assert.Equal(320, audio.Part.Samples.Length);
        Assert.All(audio.Part.Samples, s => Assert.Equal(.25f, s));
        Assert.Equal(TimeSpan.Zero, audio.Offset);
    }

    [Fact]
    public void Parts_tile_the_session_clock_and_a_one_second_gap_adds_only_the_missing_silence()
    {
        var tap = new FakeTap { Format = QueueFormat.Float(16000, 1) };
        var now = TimeSpan.Zero;
        using var capture = Capture(tap, () => now);
        capture.Start(null, new Stopwatch());
        var seen = new List<(CapturedAudio Part, TimeSpan Offset)>();
        capture.SegmentAtPauses(.01, (audio, _, offset) => seen.Add((audio, offset)));
        now = TimeSpan.FromMilliseconds(50);
        for (var i = 0; i < 5; i++) tap.Emit(Mono(160, .25f), 1);
        capture.Pulse();
        now = TimeSpan.FromMilliseconds(1110);
        tap.Emit(Mono(160, .25f), 1);
        capture.Pulse();
        seen.Add(capture.StopTimestamped());
        var samples = seen.SelectMany(part => part.Part.Samples).ToArray();
        Assert.Equal(17760, samples.Length);
        Assert.All(samples.Take(800), s => Assert.Equal(.25f, s));
        Assert.All(samples.Skip(800).Take(16800), s => Assert.Equal(0, s));
        Assert.All(samples.Skip(17600), s => Assert.Equal(.25f, s));
        var end = TimeSpan.Zero;
        foreach (var part in seen.Where(p => p.Part.Samples.Length > 0)) { Assert.Equal(end, part.Offset); end += part.Part.Duration; }
        Assert.Equal(now, end);
    }

    [Fact]
    public void Idle_progress_advances_behind_the_clock_and_never_past_buffered_audio()
    {
        var tap = new FakeTap { Format = QueueFormat.Float(16000, 1) };
        var now = TimeSpan.Zero;
        using var capture = Capture(tap, () => now);
        capture.Start(null, new Stopwatch());
        capture.SegmentAtPauses(.01, (_, _, _) => { });
        now = TimeSpan.FromSeconds(2);
        tap.Emit(Mono(1600, 0), 1);
        // Unread audio in the ring pins progress where the track ends.
        Assert.Equal(TimeSpan.Zero, capture.Progress.PendingStart);
        capture.Pulse();
        now = TimeSpan.FromSeconds(3);
        var progress = capture.Progress;
        Assert.Equal(CaptureActivity.Silent, progress.Activity);
        Assert.Equal(now - TimeSpan.FromMilliseconds(250), progress.PendingStart);
        capture.Stop();
    }

    [Fact]
    public void The_ten_minute_retained_audio_limit_matches_the_windows_loopback()
    {
        var buffer = new LoopbackAudioBuffer(SampleEncoding.Float32, 1, 8000, sizeof(float), TimeSpan.Zero);
        buffer.Append(new byte[8000 * 4 * 599]); // 599 s, under the limit
        var error = Assert.Throws<InvalidOperationException>(() => buffer.Append(new byte[8000 * 4 * 2]));
        Assert.Contains("ten minute limit", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The aggregate device description's keys and values, against the string literals the SDK header defines (AudioHardware.h,
    /// MacOSX.sdk/System/Library/Frameworks/CoreAudio.framework/Headers, line numbers read from Xcode's SDK on 10/12/2026).
    /// A misspelt key is ignored by Core Audio, so without this only the opt-in real-audio test would notice.
    /// </summary>
    [Fact]
    public void The_aggregate_description_uses_the_header_keys_and_values()
    {
        var description = CoreAudioProcessTap.AggregateDescription("TAP-UID", "AGG-UID");
        Assert.Equal(
        [
            ("name", (object)"Dictum system audio"), // kAudioAggregateDeviceNameKey, AudioHardware.h:1569
            ("uid", "AGG-UID"),                       // kAudioAggregateDeviceUIDKey, AudioHardware.h:1561
            ("private", 1),                           // kAudioAggregateDeviceIsPrivateKey, AudioHardware.h:1609
            ("stacked", 0),                           // kAudioAggregateDeviceIsStackedKey, AudioHardware.h:1618
            ("tapautostart", 0),                      // kAudioAggregateDeviceTapAutoStartKey, AudioHardware.h:1640
        ], description.Take(5));
        Assert.Equal(6, description.Count);
        Assert.Equal("taps", description[5].Key); // kAudioAggregateDeviceTapListKey, AudioHardware.h:1627
        var subTap = Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<IReadOnlyList<(string Key, object Value)>>>(description[5].Value));
        Assert.Equal(
        [
            ("uid", (object)"TAP-UID"), // kAudioSubTapUIDKey, AudioHardware.h:1861
            ("drift", 1),               // kAudioSubTapDriftCompensationKey, AudioHardware.h:1887
        ], subTap);
    }

    // ---- The IOProc side ----

    [Fact]
    public void The_buffer_list_structs_match_the_64_bit_C_layout()
    {
        Assert.Equal(16, Marshal.SizeOf<CoreAudioTaps.AudioBuffer>());
        Assert.Equal(8, (int)Marshal.OffsetOf<CoreAudioTaps.AudioBufferList>(nameof(CoreAudioTaps.AudioBufferList.First)));
        Assert.Equal(8, (int)Marshal.OffsetOf<CoreAudioTaps.AudioBuffer>(nameof(CoreAudioTaps.AudioBuffer.Data)));
    }

    [Fact]
    public void Receive_allocates_nothing_on_the_real_time_thread()
    {
        var tap = new FakeTap();
        var now = TimeSpan.FromMilliseconds(10);
        using var capture = Capture(tap, () => now);
        capture.Start(null, new Stopwatch());
        var raw = new byte[512 * 8];
        raw[100] = 1;
        tap.Emit(raw, 2); // warm up (first call JITs)
        var session = capture.LatestSession!;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 50; i++) Assert.True(TapSession.Dispatch(tap.Client, 1, 2, true, raw));
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(51, session.Callbacks);
        capture.Stop();
    }

    [Fact]
    public void A_callback_after_stop_or_restart_reaches_no_session()
    {
        var tap = new FakeTap();
        using var capture = Capture(tap, () => TimeSpan.Zero);
        capture.Start(null, new Stopwatch());
        var old = tap.Client;
        capture.Stop();
        Assert.False(TapSession.Dispatch(old, 1, 2, true, new byte[8]));
        capture.Start(null, new Stopwatch());
        Assert.NotEqual(old, tap.Client);
        Assert.False(TapSession.Dispatch(old, 1, 2, true, new byte[8]));
        Assert.True(TapSession.Dispatch(tap.Client, 1, 2, true, new byte[8]));
        capture.Stop();
    }

    /// <summary>
    /// A pulse that runs the instant the IOProc publishes the first buffer, before Receive returns: it must see that buffer's
    /// arrival (stored before the publish), so the track starts at the arrival less the buffer's duration, not at Start.
    /// </summary>
    [Fact]
    public void A_pulse_right_after_the_ioproc_publishes_a_buffer_sees_its_arrival()
    {
        var tap = new FakeTap { Format = QueueFormat.Float(16000, 1) };
        var now = TimeSpan.Zero;
        using var capture = Capture(tap, () => now);
        capture.Start(null, new Stopwatch());
        var ring = capture.LatestSession!.Ring!;
        var pulsed = 0;
        ring.AfterPublish = () => { ring.AfterPublish = null; pulsed++; capture.Pulse(); };
        now = TimeSpan.FromSeconds(1.5); // one second of audio that finished arriving at 1.5 s
        tap.Emit(Mono(16000, .25f), 1);
        Assert.Equal(1, pulsed);
        Assert.Equal(0, ring.Available); // that pulse took the buffer
        var audio = capture.StopTimestamped();
        Assert.Equal(TimeSpan.FromSeconds(.5), audio.Offset);
        Assert.Equal(16000, audio.Part.Samples.Length);
        Assert.All(audio.Part.Samples, s => Assert.Equal(.25f, s));
    }

    [Fact]
    public void Ring_wraps_in_order_and_refuses_a_write_that_does_not_fit()
    {
        var ring = new TapRing(16, 4);
        Assert.True(ring.TryWrite([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]));
        var (a, b) = ring.Peek();
        Assert.Equal(12, a.Count + b.Count);
        ring.Advance(8);
        Assert.True(ring.TryWrite([13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24])); // wraps
        Assert.False(ring.TryWrite([0, 0, 0, 0]));
        (a, b) = ring.Peek();
        Assert.Equal(Enumerable.Range(9, 16).Select(i => (byte)i), a.Concat(b));
        Assert.Equal(0, a.Count % 4);
    }

    [Fact]
    public void A_ring_overflow_fails_the_capture_instead_of_dropping_audio_silently()
    {
        var tap = new FakeTap { Format = QueueFormat.Float(16000, 1) };
        var failures = new List<Exception>();
        using var capture = Capture(tap, () => TimeSpan.FromSeconds(1));
        capture.Failed += failures.Add;
        capture.Start(null, new Stopwatch());
        for (var i = 0; i < TapSession.DefaultRingSeconds + 1; i++) tap.Emit(Mono(16000, .1f), 1);
        capture.Pulse();
        Assert.Contains("fell behind", Assert.Single(failures).Message, StringComparison.Ordinal);
        Assert.Equal([.. BringUp, .. Teardown], tap.Calls);
    }

    [Fact]
    public void A_buffer_with_the_wrong_channel_count_fails_the_capture()
    {
        var tap = new FakeTap();
        var failures = new List<Exception>();
        using var capture = Capture(tap, () => TimeSpan.FromSeconds(1));
        capture.Failed += failures.Add;
        capture.Start(null, new Stopwatch());
        tap.Emit(new byte[512 * 4], 1);
        capture.Pulse();
        Assert.Contains("layout", Assert.Single(failures).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_buffer_lists_are_counted_and_skipped()
    {
        var tap = new FakeTap();
        var failures = new List<Exception>();
        using var capture = Capture(tap, () => TimeSpan.FromSeconds(1));
        capture.Failed += failures.Add;
        capture.Start(null, new Stopwatch());
        Assert.True(TapSession.Dispatch(tap.Client, 0, 0, false, default));
        Assert.True(TapSession.Dispatch(tap.Client, 1, 2, false, default));
        capture.Pulse();
        Assert.Empty(failures);
        Assert.Equal(2, capture.LatestSession!.EmptyCallbacks);
        capture.Stop();
    }

    [Fact]
    public void A_device_that_dies_fails_the_capture_and_is_torn_down()
    {
        var tap = new FakeTap();
        var failures = new List<Exception>();
        using var capture = Capture(tap, () => TimeSpan.FromSeconds(1));
        capture.Failed += failures.Add;
        capture.Start(null, new Stopwatch());
        tap.Alive = false;
        capture.Pulse();
        Assert.Contains("stopped", Assert.Single(failures).Message, StringComparison.Ordinal);
        Assert.Equal([.. BringUp, .. Teardown], tap.Calls);
    }

    // ---- Silent denial ----

    [Fact]
    public void All_zero_buffers_report_no_audio_seen_and_the_stop_logs_one_warning()
    {
        var tap = new FakeTap();
        var now = TimeSpan.Zero;
        var log = new RecordingLog();
        using var capture = Capture(tap, () => now, log);
        capture.Start(null, new Stopwatch());
        for (var i = 1; i <= 20; i++)
        {
            now = TimeSpan.FromMilliseconds(10.67 * i);
            tap.Emit(new byte[512 * 8], 2);
        }
        now = TimeSpan.FromSeconds(2);
        var signal = capture.Signal;
        Assert.True(signal.DeviceStarted);
        Assert.False(signal.AudioSeen);
        Assert.Equal(20, signal.Buffers);
        Assert.Equal(TimeSpan.FromSeconds(2), signal.Listening);
        capture.Stop();
        capture.Stop();
        capture.Dispose();
        var warning = Assert.Single(log.Lines, l => l.Level == LogLevel.Warning);
        Assert.Contains("without one non-zero sample", warning.Message, StringComparison.Ordinal);
        Assert.Contains("2.0 s and 20 buffers", warning.Message, StringComparison.Ordinal);
        Assert.False(capture.Signal.AudioSeen); // still readable after the stop
    }

    [Fact]
    public void One_non_zero_sample_reports_audio_seen_and_no_warning()
    {
        var tap = new FakeTap();
        var now = TimeSpan.Zero;
        var log = new RecordingLog();
        using var capture = Capture(tap, () => now, log);
        capture.Start(null, new Stopwatch());
        tap.Emit(new byte[512 * 8], 2);
        Assert.False(capture.Signal.AudioSeen);
        var raw = new byte[512 * 8];
        BitConverter.TryWriteBytes(raw.AsSpan(4000), 1e-6f);
        now = TimeSpan.FromMilliseconds(21);
        tap.Emit(raw, 2);
        Assert.True(capture.Signal.AudioSeen);
        Assert.Equal(TimeSpan.FromMilliseconds(21), capture.LatestSession!.FirstNonZero);
        capture.Stop();
        Assert.DoesNotContain(log.Lines, l => l.Level == LogLevel.Warning);
    }

    // ---- Start off the caller's thread; stop and restart safety ----

    [Fact]
    public void A_stop_while_core_audio_is_still_setting_up_returns_silence_and_the_late_bring_up_closes_itself()
    {
        var tap = new FakeTap();
        var now = TimeSpan.FromSeconds(1);
        Action? pending = null;
        var failures = new List<Exception>();
        using var capture = Capture(tap, () => now, bringUp: work => pending = work);
        capture.Failed += failures.Add;
        capture.Start(null, new Stopwatch());
        Assert.Empty(tap.Calls); // Start returned before any native call
        Assert.Equal(new CaptureProgress(CaptureActivity.Silent, TimeSpan.FromSeconds(1)), capture.Progress);
        now = TimeSpan.FromSeconds(3);
        var audio = capture.StopTimestamped();
        Assert.Equal(TimeSpan.FromSeconds(1), audio.Offset);
        Assert.Equal(32000, audio.Part.Samples.Length);
        Assert.All(audio.Part.Samples, s => Assert.Equal(0, s));
        pending!(); // Open finishes after the stop
        Assert.Equal([.. BringUp, .. Teardown], tap.Calls);
        Assert.Empty(failures);
    }

    [Fact]
    public void Double_stop_and_dispose_tear_down_once_and_the_second_stop_is_empty()
    {
        var tap = new FakeTap { Format = QueueFormat.Float(16000, 1) };
        var now = TimeSpan.Zero;
        using var capture = Capture(tap, () => now);
        capture.Start(null, new Stopwatch());
        now = TimeSpan.FromMilliseconds(20);
        tap.Emit(Mono(320, .25f), 1);
        var first = capture.StopTimestamped();
        Assert.Equal(320, first.Part.Samples.Length);
        var second = capture.StopTimestamped();
        Assert.Empty(second.Part.Samples);
        Assert.Equal(TimeSpan.FromMilliseconds(20), second.Offset);
        capture.Dispose();
        capture.Dispose();
        Assert.Equal([.. BringUp, .. Teardown], tap.Calls);
        Assert.Empty(new ProcessTapCapture(new RecordingLog(), () => new FakeTap()).Stop().Samples); // never started
    }

    [Fact]
    public void A_restart_closes_the_old_session_first_and_the_new_track_starts_clean()
    {
        var first = new FakeTap { Format = QueueFormat.Float(16000, 1) };
        var second = new FakeTap { Format = QueueFormat.Float(16000, 1) };
        var taps = new Queue<FakeTap>([first, second]);
        var now = TimeSpan.Zero;
        using var capture = new ProcessTapCapture(new RecordingLog(), () => taps.Dequeue(), () => now, work => work(), work => work());
        capture.Start(null, new Stopwatch());
        now = TimeSpan.FromMilliseconds(10);
        first.Emit(Mono(160, .75f), 1);
        capture.Pulse(); // moves the first run's audio into its track, so a track reused across the restart would show (320 samples)
        capture.Start(null, new Stopwatch());
        Assert.Equal([.. BringUp, .. Teardown], first.Calls);
        Assert.False(TapSession.Dispatch(first.Client, 1, 1, true, new byte[4]));
        now = TimeSpan.FromMilliseconds(20);
        second.Emit(Mono(160, .25f), 1);
        var audio = capture.Stop();
        Assert.Equal(160, audio.Samples.Length);
        Assert.All(audio.Samples, s => Assert.Equal(.25f, s));
    }

    [Fact]
    public void Both_segmentation_overloads_cut_at_pauses()
    {
        var tap = new FakeTap { Format = QueueFormat.Float(16000, 1) };
        var now = TimeSpan.Zero;
        using var capture = Capture(tap, () => now);
        IAudioCapture asMicrophone = capture;
        var parts = new List<CapturedAudio>();
        capture.Start(null, Stopwatch.GetTimestamp());
        asMicrophone.SegmentAtPauses(.01, (part, _) => parts.Add(part)); // the path LiveTwoTrackSource takes on the Mac today
        now = TimeSpan.FromSeconds(1);
        tap.Emit(Mono(16000, 0), 1);
        capture.Pulse();
        Assert.NotEmpty(parts);
        capture.Stop();
    }

    // ---- Real Core Audio ----

    [Fact]
    public void Real_process_tap_starts_delivers_buffers_and_leaves_no_device_behind_on_a_mac()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS() && TestEnv.Get("AUDIO_TESTS") == "1", "Set DICTUM_AUDIO_TESTS=1 on a Mac (taps the Mac's output for two seconds; audio stays in memory).");
        Assert.SkipUnless(OperatingSystem.IsMacOSVersionAtLeast(14, 2), "Core Audio process taps need macOS 14.2 or later.");

        var log = new RecordingLog();
        var failures = new ConcurrentQueue<Exception>();
        using var capture = ProcessTapCapture.TryCreate(log)!;
        capture.Failed += failures.Enqueue;
        var clock = Stopwatch.StartNew();
        capture.Start(null, clock);
        var wait = Stopwatch.StartNew();
        while (!capture.Signal.DeviceStarted && failures.IsEmpty && wait.Elapsed < TimeSpan.FromSeconds(20)) Thread.Sleep(20);
        output.WriteLine($"Device started after {wait.ElapsedMilliseconds} ms (bring-up runs off the calling thread).");
        var uid = capture.LatestSession!.AggregateUid;
        // While the capture runs this process sees its aggregate as an input device (the raw HAL list shows it, which is what
        // makes the next two checks meaningful); the list Settings shows and the microphone resolves from must not.
        var listedDuring = CaptureDevices.RawInputs().Any(d => d.Id == uid);
        var offeredDuring = CaptureDevices.Inputs().Any(d => d.Id == uid) || CaptureDevices.List().Any(d => d.Id == uid);
        Thread.Sleep(2000);
        var signal = capture.Signal;
        var audio = capture.StopTimestamped();
        var session = capture.LatestSession!;
        foreach (var line in log.Lines) output.WriteLine($"{line.Level}: {line.Message}");
        output.WriteLine($"Signal: {signal}; format {session.Format}; aggregate {uid} in the raw input list while running: {listedDuring}; offered as a microphone: {offeredDuring}.");
        output.WriteLine(signal.AudioSeen
            ? "Non-zero audio arrived: this process may record system audio and something was playing."
            : "Never non-zero: silently denied (expected for a bare dotnet test host) or nothing was playing.");

        Assert.Empty(failures);
        Assert.DoesNotContain(log.Lines, l => l.Level == LogLevel.Error);
        // The real translation found this process's Core Audio process object, so the tap excluded it.
        Assert.DoesNotContain(log.Lines, l => l.Message.Contains("excludes no process", StringComparison.Ordinal));
        Assert.True(signal.DeviceStarted);
        Assert.True(listedDuring, "the running capture's aggregate was not in the raw HAL input list, so the filter check below proves nothing");
        Assert.False(offeredDuring, "the running capture's aggregate was offered as a microphone (CaptureDevices.Inputs/List)");
        Assert.True(signal.Buffers > 50, $"only {signal.Buffers} IOProc calls in two seconds");
        Assert.NotNull(session.Format);
        Assert.True(session.TeardownClean);
        Assert.InRange(audio.Part.Duration.TotalSeconds, 1.5, 3.5);
        if (!signal.AudioSeen) Assert.Contains(log.Lines, l => l.Level == LogLevel.Warning && l.Message.Contains("without one non-zero sample", StringComparison.Ordinal));
        // AudioHardwareDestroyAggregateDevice is asynchronous (AudioHardware.h:673-674): give it a moment, then look.
        var gone = Stopwatch.StartNew();
        while (CaptureDevices.RawInputs().Any(d => d.Id == uid) && gone.Elapsed < TimeSpan.FromSeconds(3)) Thread.Sleep(50);
        Assert.DoesNotContain(CaptureDevices.RawInputs(), d => d.Id.StartsWith(TapSession.AggregateUidPrefix, StringComparison.Ordinal));
    }

    // ---- Helpers ----

    private static byte[] Sine(int frames, int channels)
    {
        var raw = new byte[frames * channels * 4];
        for (var i = 0; i < frames; i++)
        {
            var sample = (float)(.25 * Math.Sin(2 * Math.PI * 440 * i / 48000));
            for (var c = 0; c < channels; c++) BitConverter.TryWriteBytes(raw.AsSpan((i * channels + c) * 4), sample);
        }
        return raw;
    }

    private static byte[] Mono(int frames, float value)
    {
        var raw = new byte[frames * 4];
        for (var i = 0; i < frames; i++) BitConverter.TryWriteBytes(raw.AsSpan(i * 4), value);
        return raw;
    }

    /// <summary>Records every native call by name (IsAlive aside, which the pulse polls, and TranslatePid, which makes nothing to
    /// tear down and is kept in <see cref="TranslatedPid"/>); a step in <see cref="Fail"/> returns that status.</summary>
    private sealed class FakeTap : IProcessTapNative
    {
        public List<string> Calls { get; } = [];
        public Dictionary<string, int> Fail { get; } = [];
        public CoreAudio.StreamDescription Format = QueueFormat.Float(48000, 2);
        public string? Uid = "TAP-UID";
        public string? AggregateUid;
        public bool Alive = true;
        public nint Client;

        private int Call(string name)
        {
            Calls.Add(name);
            return Fail.TryGetValue(name, out var status) ? status : 0;
        }

        public void Emit(byte[] raw, int channels) => Assert.True(TapSession.Dispatch(Client, 1, channels, true, raw));

        public uint OwnProcess = 164;
        public int TranslateStatus;
        public int? TranslatedPid;
        public uint[]? Excluded;
        public int TranslatePid(int pid, out uint processObject) { TranslatedPid = pid; processObject = TranslateStatus == 0 ? OwnProcess : 0; return TranslateStatus; }
        public int CreateTap(IReadOnlyList<uint> excludedProcesses, out uint tap) { Excluded = [.. excludedProcesses]; tap = 7; return Call("CreateTap"); }
        public int ReadTapUid(uint tap, out string? uid) { uid = Uid; return Call("ReadTapUid"); }
        public int ReadTapFormat(uint tap, out CoreAudio.StreamDescription format) { format = Format; return Call("ReadTapFormat"); }
        public int CreateAggregate(string tapUid, string aggregateUid, out uint device) { AggregateUid = aggregateUid; device = 9; return Call("CreateAggregate"); }
        public int CreateIOProc(uint device, nint client, out nint proc) { Client = client; proc = 11; return Call("CreateIOProc"); }
        public int Start(uint device, nint proc) => Call("Start");
        public int Stop(uint device, nint proc) => Call("Stop");
        public int DestroyIOProc(uint device, nint proc) => Call("DestroyIOProc");
        public int DestroyAggregate(uint device) => Call("DestroyAggregate");
        public int DestroyTap(uint tap) => Call("DestroyTap");
        public int IsAlive(uint device, out bool alive) { alive = Alive; return 0; }
    }
}
