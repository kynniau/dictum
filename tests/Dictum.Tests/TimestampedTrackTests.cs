using Dictum.Audio;
using NAudio.Wave;

namespace Dictum.Tests;

/// <summary>
/// The shared timing layer of the system-audio track (TimestampedTrack), pinned once and platform-free: anchoring on the
/// first batch, the 250 ms gap grace, the 500 ms stall, idle progress, the stop boundary and the known limit of a batch
/// delayed past the grace. Windows' LoopbackCapture and the Mac's ProcessTapCapture both delegate here.
/// </summary>
public class TimestampedTrackTests
{
    private static readonly WaveFormat Mono16k = WaveFormat.CreateIeeeFloatWaveFormat(16000, 1);
    private static readonly TimeSpan Tick = TimeSpan.FromTicks(1);

    private static ReadOnlyMemory<byte>[] Batch(int frames, float value)
    {
        var raw = new byte[frames * sizeof(float)];
        for (var i = 0; i < frames; i++) BitConverter.TryWriteBytes(raw.AsSpan(i * 4), value);
        return [raw];
    }

    private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    [Fact]
    public void The_thresholds_are_250_and_500_ms()
    {
        Assert.Equal(Ms(250), TimestampedTrack.Grace);
        Assert.Equal(Ms(500), TimestampedTrack.Stall);
    }

    [Fact]
    public void The_first_batch_anchors_the_track_at_its_arrival_less_its_duration()
    {
        var track = new TimestampedTrack(Mono16k, TimeSpan.Zero);
        track.AppendBatch(TimeSpan.FromSeconds(1.5), Batch(16000, .25f)); // one second that finished arriving at 1.5 s
        Assert.Equal(TimeSpan.FromSeconds(1.5), track.End);
        var (part, offset) = track.Stop(TimeSpan.FromSeconds(1.5));
        Assert.Equal(TimeSpan.FromSeconds(.5), offset);
        Assert.Equal(16000, part.Samples.Length);
        Assert.All(part.Samples, s => Assert.Equal(.25f, s));
    }

    [Fact]
    public void A_batch_split_over_several_parts_is_timed_as_one()
    {
        var track = new TimestampedTrack(Mono16k, TimeSpan.Zero);
        track.AppendBatch(Ms(100), [.. Batch(800, .25f), .. Batch(800, .5f)]);
        var (part, offset) = track.Stop(Ms(100));
        Assert.Equal(TimeSpan.Zero, offset);
        Assert.Equal(1600, part.Samples.Length);
        Assert.All(part.Samples.Skip(800), s => Assert.Equal(.5f, s));
    }

    [Fact]
    public void A_gap_of_exactly_250_ms_adds_no_silence()
    {
        var track = new TimestampedTrack(Mono16k, TimeSpan.Zero);
        track.AppendBatch(Ms(100), Batch(1600, .25f)); // 0 to 100 ms
        track.AppendBatch(Ms(100) + Ms(250) + Ms(10), Batch(160, .5f)); // starts exactly 250 ms after the end
        var (part, _) = track.Stop(TimeSpan.Zero);
        Assert.Equal(1760, part.Samples.Length);
        Assert.All(part.Samples.Skip(1600), s => Assert.Equal(.5f, s));
    }

    [Fact]
    public void A_gap_just_over_250_ms_is_filled_with_silence_up_to_the_batch_start()
    {
        var track = new TimestampedTrack(Mono16k, TimeSpan.Zero);
        track.AppendBatch(Ms(100), Batch(1600, .25f));
        track.AppendBatch(Ms(100) + Ms(250) + Ms(10) + Tick, Batch(160, .5f)); // starts 250 ms and one tick after the end
        var (part, _) = track.Stop(TimeSpan.Zero);
        Assert.Equal(1600 + 4000 + 160, part.Samples.Length); // 250 ms of zeros at 16 kHz
        Assert.All(part.Samples.Take(1600), s => Assert.Equal(.25f, s));
        Assert.All(part.Samples.Skip(1600).Take(4000), s => Assert.Equal(0, s));
        Assert.All(part.Samples.Skip(5600), s => Assert.Equal(.5f, s));
    }

    [Fact]
    public void A_stall_of_exactly_500_ms_adds_nothing_and_just_over_fills_to_250_ms_behind_the_clock()
    {
        var track = new TimestampedTrack(Mono16k, TimeSpan.Zero);
        track.Pulse(TimeSpan.FromSeconds(5), pending: false); // not anchored yet: nothing to measure a stall from
        Assert.Equal(TimeSpan.Zero, track.End);
        track.AppendBatch(Ms(100), Batch(1600, .25f));
        track.Pulse(Ms(600), pending: false);
        Assert.Equal(Ms(100), track.End);
        track.Pulse(Ms(600) + Tick, pending: true); // the transport still holds audio
        Assert.Equal(Ms(100), track.End);
        track.Pulse(Ms(600) + Tick, pending: false);
        Assert.Equal(Ms(350), track.End);
    }

    [Fact]
    public void Idle_progress_trails_the_clock_by_the_grace_only_when_allowed_and_never_passes_buffered_speech()
    {
        var quiet = new TimestampedTrack(Mono16k, TimeSpan.Zero);
        quiet.SegmentAtPauses(.01, (_, _, _) => { });
        quiet.AppendBatch(Ms(100), Batch(1600, 0));
        Assert.Equal(new CaptureProgress(CaptureActivity.Silent, Ms(100)), quiet.Progress(null));
        Assert.Equal(new CaptureProgress(CaptureActivity.Silent, Ms(750)), quiet.Progress(TimeSpan.FromSeconds(1)));
        Assert.Equal(Ms(100), quiet.Progress(Ms(300)).PendingStart); // 50 ms behind the clock is before the end: no change

        var speech = new TimestampedTrack(Mono16k, TimeSpan.Zero);
        speech.SegmentAtPauses(.01, (_, _, _) => { });
        speech.AppendBatch(Ms(100), Batch(1600, .25f));
        Assert.Equal(TimeSpan.Zero, speech.Progress(TimeSpan.FromSeconds(5)).PendingStart);
    }

    [Fact]
    public void Stop_fills_silence_to_the_boundary_and_seal_does_not()
    {
        var track = new TimestampedTrack(Mono16k, TimeSpan.Zero);
        track.AppendBatch(Ms(100), Batch(1600, .25f));
        var (part, offset) = track.Stop(TimeSpan.FromSeconds(1));
        Assert.Equal(TimeSpan.Zero, offset);
        Assert.Equal(16000, part.Samples.Length);
        Assert.All(part.Samples.Skip(1600), s => Assert.Equal(0, s));
        Assert.Empty(track.Stop(TimeSpan.FromSeconds(2)).Part.Samples); // sealed

        var never = new TimestampedTrack(SampleEncoding.Float32, 1, 16000, sizeof(float), TimeSpan.FromSeconds(2));
        var silent = never.Stop(TimeSpan.FromSeconds(3)); // no batch ever: silence from the origin to the boundary
        Assert.Equal(TimeSpan.FromSeconds(2), silent.Offset);
        Assert.Equal(16000, silent.Part.Samples.Length);

        var failed = new TimestampedTrack(Mono16k, TimeSpan.Zero);
        failed.AppendBatch(Ms(100), Batch(1600, .25f));
        Assert.Equal(1600, failed.Seal().Part.Samples.Length);
    }

    /// <summary>The known limit on <see cref="TimestampedTrack.Grace"/>, pinned so a change to it is deliberate.</summary>
    [Fact]
    public void A_batch_delayed_past_the_grace_lands_after_the_synthesised_silence_shifted_later_and_runs_past_stop()
    {
        var track = new TimestampedTrack(Mono16k, TimeSpan.Zero);
        track.AppendBatch(Ms(100), Batch(1600, .25f)); // 0 to 100 ms, on time
        track.Pulse(Ms(900), pending: false); // the next batch (really 100 to 200 ms) is late: silence to 650 ms
        Assert.Equal(Ms(650), track.End);
        track.AppendBatch(Ms(1000), Batch(1600, .5f)); // arrives 800 ms late: computed start 900 ms, within the grace of 650 ms
        var (part, _) = track.Stop(Ms(700));
        Assert.All(part.Samples.Skip(1600).Take(8800), s => Assert.Equal(0, s));
        Assert.All(part.Samples.Skip(10400), s => Assert.Equal(.5f, s)); // speech kept, at 650 ms: 550 ms later than it played
        Assert.Equal(12000, part.Samples.Length); // ends at 750 ms, 50 ms past the 700 ms stop
    }
}
