using System;
using System.Linq;
using System.Threading.Tasks;
using Matter.Contracts;
using Xunit;

namespace Matter.Telemetry.Tests;

public sealed class PipelineTests
{
    private static readonly System.Threading.CancellationToken Ct = TestContext.Current.CancellationToken;

    private static (TelemetryPipeline Pipeline, RecordingSink Sink, ManualTimeProvider Time) Create(TelemetryOptions? options = null, RecordingSink? sink = null)
    {
        var time = new ManualTimeProvider();
        var s = sink ?? new RecordingSink();
        return (new TelemetryPipeline(options ?? Make.Options(), s, time, Make.NoDelay), s, time);
    }

    /// <summary>Pumps, advances past the reorder and gap grace windows, and pumps again until nothing more is written.</summary>
    private static async Task SettleAsync(TelemetryPipeline p, ManualTimeProvider time)
    {
        for (var i = 0; i < 1000; i++)
        {
            await p.PumpAsync(Ct);
            time.Advance(TimeSpan.FromSeconds(10));
            await p.PumpAsync(Ct);
            if (p.QueueDepth == 0 && p.HeldForOrdering == 0 && p.PendingWrite == 0 && !p.SinkFailing)
            {
                return;
            }
        }
    }

    /// <summary>Moves events into the ordering stage, then lets the hold window pass so the next pump releases them.</summary>
    private static async Task PumpPastHoldAsync(TelemetryPipeline p, ManualTimeProvider time)
    {
        await p.PumpAsync(Ct);
        time.Advance(TimeSpan.FromSeconds(3));
        await p.PumpAsync(Ct);
    }

    [Fact]
    public async Task Events_are_released_in_source_time_order_after_the_hold_window()
    {
        var (p, sink, time) = Create();
        p.TryEnqueue(Make.Event(1, sourceOffset: TimeSpan.FromSeconds(3), collectedAt: Make.Base), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(2, sourceOffset: TimeSpan.FromSeconds(1), collectedAt: Make.Base), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(3, sourceOffset: TimeSpan.FromSeconds(2), collectedAt: Make.Base), TelemetryPriority.Low);

        Assert.Equal(0, await p.PumpAsync(Ct));
        Assert.Empty(sink.All);

        await SettleAsync(p, time);
        Assert.Equal([2L, 3L, 1L], sink.All.Select(x => x.Event.CollectorSequence));
        Assert.Equal([2L], sink.All.Where(x => x.Event.CollectorSequence != 1).Select(x => x.Event.CollectorSequence).Take(1));
        Assert.Equal(DeliveryNotes.OutOfSequence, sink.All.Single(x => x.Event.CollectorSequence == 1).Notes);
    }

    [Fact]
    public async Task Event_arriving_after_a_later_one_was_released_is_marked_late()
    {
        var (p, sink, time) = Create();
        p.TryEnqueue(Make.Event(1, sourceOffset: TimeSpan.FromSeconds(10)), TelemetryPriority.Low);
        await SettleAsync(p, time);
        p.TryEnqueue(Make.Event(2, sourceOffset: TimeSpan.FromSeconds(1)), TelemetryPriority.Low);
        await SettleAsync(p, time);

        Assert.Equal(2, sink.All.Count);
        Assert.True(sink.All[1].Notes.HasFlag(DeliveryNotes.Late));
        Assert.Equal(1, p.Counters.Late);
    }

    [Fact]
    public async Task Duplicate_events_are_written_once()
    {
        var (p, sink, time) = Create();
        p.TryEnqueue(Make.Event(1, dedup: "same"), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(2, dedup: "same"), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(3, dedup: "other"), TelemetryPriority.Low);
        await SettleAsync(p, time);

        Assert.Equal(2, sink.All.Count);
        Assert.Equal(1, p.Counters.Duplicates);
        Assert.DoesNotContain(sink.All, x => x.Event.Payload is CollectionGapPayload);
    }

    [Fact]
    public async Task Missing_sequence_numbers_produce_a_gap_event()
    {
        var (p, sink, time) = Create();
        p.TryEnqueue(Make.Event(1), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(2), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(5), TelemetryPriority.Low);
        await SettleAsync(p, time);

        var gap = Assert.Single(sink.All, x => x.Event.Payload is CollectionGapPayload);
        var payload = Assert.IsType<CollectionGapPayload>(gap.Event.Payload);
        Assert.Equal(CollectionGapReason.SequenceGap, payload.Reason);
        Assert.Equal(2, payload.MissingCount);
        Assert.Equal("synthetic", payload.AffectedCollectorId);
        Assert.Equal(TelemetrySource.Pipeline, gap.Event.Provenance.Source);
    }

    [Fact]
    public async Task Reordered_sequence_numbers_within_grace_do_not_produce_a_gap()
    {
        var (p, sink, time) = Create();
        p.TryEnqueue(Make.Event(1), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(3), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(2), TelemetryPriority.Low);
        await SettleAsync(p, time);

        Assert.Equal(3, sink.All.Count);
        Assert.Equal(0, p.Counters.GapEvents);
    }

    [Fact]
    public async Task Events_with_the_same_dedup_key_after_a_restart_do_not_hide_sequence_accounting()
    {
        var (p, sink, time) = Create();
        var e2 = Guid.NewGuid();
        p.TryEnqueue(Make.Event(1, dedup: "fact"), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(1, dedup: "fact", epoch: e2), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(2, epoch: e2), TelemetryPriority.Low);
        await SettleAsync(p, time);

        Assert.Equal(2, sink.All.Count);
        Assert.Equal(0, p.Counters.GapEvents);
    }

    [Fact]
    public async Task Malformed_events_are_rejected_and_counted_without_stopping_the_stream()
    {
        var (p, sink, time) = Create();
        p.TryEnqueue(Make.Event(1), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(2, dedup: "bad\u0000key"), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(3, sourceOffset: TimeSpan.FromDays(400)), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(4), TelemetryPriority.Low);
        await SettleAsync(p, time);

        Assert.Equal(2, sink.All.Count(x => x.Event.Payload is ProcessExitedPayload));
        Assert.Equal(2, p.Counters.RejectedInvalid);
    }

    [Fact]
    public async Task Synthetic_events_are_rejected_when_not_explicitly_allowed()
    {
        var options = Make.Options() with { Validation = new TelemetryValidationOptions() };
        var (p, sink, time) = Create(options);
        p.TryEnqueue(Make.Event(1), TelemetryPriority.Low);
        await SettleAsync(p, time);
        Assert.DoesNotContain(sink.All, x => x.Event.Payload is ProcessExitedPayload);
        Assert.Equal(1, p.Counters.RejectedInvalid);
    }

    [Fact]
    public async Task Queue_exhaustion_sheds_low_priority_first_and_reports_overflow()
    {
        var (p, sink, time) = Create(Make.Options(low: 10, normal: 10, high: 10, critical: 10));
        long seq = 0;
        for (var i = 0; i < 100; i++)
        {
            p.TryEnqueue(Make.Event(++seq, collector: "flood"), TelemetryPriority.Low);
        }

        for (var i = 0; i < 5; i++)
        {
            Assert.True(p.TryEnqueue(Make.Event(++seq, collector: "flood", payload: Make.Service()), TelemetryPriority.High));
        }

        Assert.Equal(90, p.Counters.Dropped(TelemetryPriority.Low));
        Assert.Equal(0, p.Counters.Dropped(TelemetryPriority.High));

        await SettleAsync(p, time);
        Assert.Equal(5, sink.All.Count(x => x.Event.Payload is ServiceInstalledPayload));
        Assert.Equal(10, sink.All.Count(x => x.Event.Payload is ProcessExitedPayload));
        var gaps = sink.All.Select(x => x.Event.Payload).OfType<CollectionGapPayload>().ToList();
        Assert.Equal(90, gaps.Where(g => g.Reason == CollectionGapReason.QueueOverflow).Sum(g => g.MissingCount ?? 0));
        Assert.True(DegradedOrWorse(await p.CheckAsync(Ct)));
    }

    private static bool DegradedOrWorse(HealthReport r) => r.State >= HealthState.Degraded;

    [Fact]
    public async Task Critical_events_are_never_displaced_by_floods_of_lower_classes()
    {
        var (p, sink, time) = Create(Make.Options(low: 5, normal: 5, high: 5, critical: 5));
        var gap = new CollectionGapPayload { Reason = CollectionGapReason.CollectorRestarted, AffectedCollectorId = "x" };
        for (var i = 1; i <= 1000; i++)
        {
            p.TryEnqueue(Make.Event(i, collector: "flood"), TelemetryPriority.Low);
            p.TryEnqueue(Make.Event(i, collector: "flood2", payload: Make.Service()), TelemetryPriority.High);
        }

        Assert.True(p.TryEnqueue(Make.Event(1, collector: "sup", payload: gap), TelemetryPriority.Critical));
        await SettleAsync(p, time);
        Assert.Contains(sink.All, x => x.Event.Provenance.CollectorId == "sup");
        Assert.Equal(0, p.Counters.Dropped(TelemetryPriority.Critical));
    }

    [Fact]
    public async Task Drop_of_the_final_events_is_still_reported()
    {
        var (p, sink, time) = Create(Make.Options(low: 2));
        for (var i = 1; i <= 5; i++)
        {
            p.TryEnqueue(Make.Event(i), TelemetryPriority.Low);
        }

        await SettleAsync(p, time);
        var overflow = sink.All.Select(x => x.Event.Payload).OfType<CollectionGapPayload>().Single(g => g.Reason == CollectionGapReason.QueueOverflow);
        Assert.Equal(3, overflow.MissingCount);
    }

    [Fact]
    public async Task High_volume_stream_stays_bounded_and_every_event_is_accounted_for()
    {
        var options = Make.Options(low: 5000, normal: 5000, high: 5000, critical: 100, batch: 500);
        var (p, sink, time) = Create(options);
        const int total = 200_000;
        var maxDepth = 0;
        var maxHeld = 0;
        for (var i = 1; i <= total; i++)
        {
            p.TryEnqueue(Make.Event(i, sourceOffset: TimeSpan.FromMilliseconds(i)), TelemetryPriority.Low);
            if (i % 2500 == 0)
            {
                time.Advance(TimeSpan.FromSeconds(3));
                await p.PumpAsync(Ct);
                maxDepth = Math.Max(maxDepth, p.QueueDepth);
                maxHeld = Math.Max(maxHeld, p.HeldForOrdering);
            }
        }

        await SettleAsync(p, time);
        var c = p.Counters;
        Assert.Equal(total, c.Received);
        Assert.Equal(c.Received, c.Released + c.TotalDropped + c.RejectedInvalid + c.Duplicates);
        Assert.True(maxDepth <= p.QueueCapacity);
        Assert.True(maxHeld <= options.MaxReorderBuffer + options.BatchSize);
        Assert.True(c.TotalDropped > 0, "the test must actually exceed the queue capacity");
        var reported = sink.All.Select(x => x.Event.Payload).OfType<CollectionGapPayload>().Sum(g => g.MissingCount ?? 0);
        Assert.Equal(c.TotalDropped, reported);
        Assert.Equal(c.Released + c.GapEvents, c.Written);
    }

    [Fact]
    public async Task Sink_failure_is_retried_reported_and_recorded_as_a_gap_after_recovery()
    {
        var sink = new RecordingSink { FailuresRemaining = 100 };
        var (p, _, time) = Create(Make.Options(low: 10), sink);
        for (var i = 1; i <= 5; i++)
        {
            p.TryEnqueue(Make.Event(i), TelemetryPriority.Low);
        }

        await PumpPastHoldAsync(p, time);
        Assert.True(p.SinkFailing);
        Assert.Equal(HealthState.Unhealthy, (await p.CheckAsync(Ct)).State);
        Assert.True(p.Counters.SinkFailures >= 3);
        Assert.Empty(sink.All);

        // While the sink is down the queue fills and then sheds, with every drop counted.
        for (var i = 6; i <= 40; i++)
        {
            p.TryEnqueue(Make.Event(i), TelemetryPriority.Low);
        }

        Assert.Equal(25, p.Counters.Dropped(TelemetryPriority.Low));
        Assert.True(p.QueueDepth <= 10);

        sink.FailuresRemaining = 0;
        await SettleAsync(p, time);
        Assert.False(p.SinkFailing);
        var gaps = sink.All.Select(x => x.Event.Payload).OfType<CollectionGapPayload>().ToList();
        var sinkGap = Assert.Single(gaps, g => g.Reason == CollectionGapReason.SinkFailure);
        Assert.Equal(25, sinkGap.MissingCount);
        Assert.Equal(15, sink.All.Count(x => x.Event.Payload is ProcessExitedPayload));
    }

    [Fact]
    public async Task A_throwing_sink_is_treated_as_a_failure_not_a_crash()
    {
        var sink = new RecordingSink { Throw = true };
        var (p, _, time) = Create(sink: sink);
        p.TryEnqueue(Make.Event(1), TelemetryPriority.Low);
        await PumpPastHoldAsync(p, time);
        Assert.True(p.SinkFailing);
        Assert.Equal(3, sink.Calls);

        sink.Throw = false;
        await SettleAsync(p, time);
        Assert.Contains(sink.All, x => x.Event.Payload is ProcessExitedPayload);
    }

    [Fact]
    public async Task Health_is_healthy_when_nothing_has_been_lost()
    {
        var (p, _, time) = Create();
        p.TryEnqueue(Make.Event(1), TelemetryPriority.Low);
        await SettleAsync(p, time);
        var report = await p.CheckAsync(Ct);
        Assert.Equal(HealthState.Healthy, report.State);
        Assert.Equal(1, report.Counters["written"]);
    }

    [Fact]
    public async Task Degraded_state_clears_after_the_window_but_counters_remember_the_loss()
    {
        var (p, _, time) = Create(Make.Options(low: 1));
        p.TryEnqueue(Make.Event(1), TelemetryPriority.Low);
        p.TryEnqueue(Make.Event(2), TelemetryPriority.Low);
        Assert.Equal(HealthState.Degraded, (await p.CheckAsync(Ct)).State);
        time.Advance(TimeSpan.FromMinutes(10));
        var later = await p.CheckAsync(Ct);
        Assert.Equal(HealthState.Healthy, later.State);
        Assert.Equal(1, later.Counters["dropped_low"]);
    }

    [Fact]
    public async Task Critical_drops_make_the_pipeline_unhealthy()
    {
        var (p, _, _) = Create(Make.Options(critical: 1));
        var gap = new CollectionGapPayload { Reason = CollectionGapReason.CollectorRestarted, AffectedCollectorId = "x" };
        p.TryEnqueue(Make.Event(1, payload: gap), TelemetryPriority.Critical);
        Assert.False(p.TryEnqueue(Make.Event(2, payload: gap), TelemetryPriority.Critical));
        Assert.Equal(HealthState.Unhealthy, (await p.CheckAsync(Ct)).State);
    }

    [Fact]
    public async Task Delayed_source_events_are_flagged_and_lag_is_tracked()
    {
        var (p, sink, time) = Create();
        p.TryEnqueue(Make.Event(1, collectedAt: Make.Base.AddMinutes(5)), TelemetryPriority.Low);
        time.Advance(TimeSpan.FromMinutes(6));
        await SettleAsync(p, time);
        Assert.True(sink.All[0].Notes.HasFlag(DeliveryNotes.Delayed));
        Assert.Equal(300_000, p.Counters.MaxLagMilliseconds);
    }

    [Fact]
    public void Invalid_options_are_rejected_at_construction()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TelemetryPipeline(Make.Options(low: 0), new RecordingSink(), new ManualTimeProvider()));
    }

    [Fact]
    public async Task Flush_releases_everything_held_for_ordering()
    {
        var (p, sink, _) = Create();
        p.TryEnqueue(Make.Event(1), TelemetryPriority.Low);
        Assert.Equal(1, await p.FlushAsync(Ct));
        Assert.Single(sink.All);
    }
}
