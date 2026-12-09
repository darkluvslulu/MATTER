using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;
using Xunit;

namespace Matter.Telemetry.Tests;

public sealed class BufferTests
{
    [Fact]
    public void Dequeues_highest_priority_first_and_fifo_within_class()
    {
        using var q = new PriorityIngestBuffer<int>(10, 10, 10, 10);
        q.TryEnqueue(TelemetryPriority.Low, 1);
        q.TryEnqueue(TelemetryPriority.High, 2);
        q.TryEnqueue(TelemetryPriority.High, 3);
        q.TryEnqueue(TelemetryPriority.Critical, 4);
        var order = new List<int>();
        while (q.TryDequeue(out var item, out _))
        {
            order.Add(item);
        }

        Assert.Equal([4, 2, 3, 1], order);
    }

    [Fact]
    public void Full_class_drops_newest_and_never_blocks_other_classes()
    {
        using var q = new PriorityIngestBuffer<int>(2, 2, 2, 2);
        Assert.True(q.TryEnqueue(TelemetryPriority.Low, 1));
        Assert.True(q.TryEnqueue(TelemetryPriority.Low, 2));
        Assert.False(q.TryEnqueue(TelemetryPriority.Low, 3));
        Assert.True(q.TryEnqueue(TelemetryPriority.High, 9));
        Assert.Equal(1, q.Dropped(TelemetryPriority.Low));
        Assert.Equal(1.0, q.Pressure);
        Assert.Equal(2, q.HighWaterMark(TelemetryPriority.Low));
    }

    [Fact]
    public void Concurrent_producers_never_exceed_capacity_and_every_item_is_accounted()
    {
        using var q = new PriorityIngestBuffer<int>(100, 100, 100, 100);
        Parallel.For(0, 8, _ =>
        {
            for (var i = 0; i < 5000; i++)
            {
                q.TryEnqueue(TelemetryPriority.Normal, i);
            }
        });

        Assert.Equal(100, q.Count);
        Assert.Equal(8 * 5000, q.Enqueued(TelemetryPriority.Normal) + q.Dropped(TelemetryPriority.Normal));
    }

    [Fact]
    public async Task Wait_times_out_when_empty()
    {
        using var q = new PriorityIngestBuffer<int>(1, 1, 1, 1);
        Assert.False(await q.WaitAsync(TimeSpan.FromMilliseconds(10), TestContext.Current.CancellationToken));
    }
}

public sealed class DuplicateFilterTests
{
    [Fact]
    public void Detects_repeats_within_ttl_and_forgets_after()
    {
        var f = new DuplicateFilter(10, TimeSpan.FromMinutes(1));
        Assert.False(f.IsDuplicate("a", Make.Base));
        Assert.True(f.IsDuplicate("a", Make.Base.AddSeconds(30)));
        Assert.False(f.IsDuplicate("a", Make.Base.AddMinutes(2)));
    }

    [Fact]
    public void Memory_is_bounded_by_capacity()
    {
        var f = new DuplicateFilter(100, TimeSpan.FromHours(1));
        for (var i = 0; i < 10_000; i++)
        {
            f.IsDuplicate($"k{i}", Make.Base);
        }

        Assert.Equal(100, f.Count);
        Assert.False(f.IsDuplicate("k0", Make.Base));
    }
}

public sealed class GapTrackerTests
{
    [Fact]
    public void Stream_state_is_bounded()
    {
        var t = new SequenceGapTracker(8, 8);
        for (var i = 0; i < 1000; i++)
        {
            t.RecordEnqueued("c", Guid.NewGuid(), 1, Make.Base);
        }

        Assert.Equal(8, t.StreamCount);
    }

    [Fact]
    public void Holes_above_the_bound_are_force_reported_so_memory_stays_bounded()
    {
        var t = new SequenceGapTracker(4, 3);
        var epoch = Guid.NewGuid();
        t.RecordEnqueued("c", epoch, 1, Make.Base);
        foreach (var s in new long[] { 3, 5, 7, 9 })
        {
            t.RecordEnqueued("c", epoch, s, Make.Base);
        }

        var findings = t.Sweep(Make.Base, TimeSpan.FromHours(1));
        Assert.NotEmpty(findings);
        Assert.All(findings, f => Assert.Equal(CollectionGapReason.SequenceGap, f.Reason));
    }
}

public sealed class SupervisorTests
{
    private sealed class Scripted(string id, params Func<ITelemetryContext, CancellationToken, Task>[] runs) : ITelemetryCollector
    {
        private int _next;

        public CollectorDescriptor Descriptor { get; } = new(id, "1", TelemetrySource.Synthetic, "test");

        public List<Guid> Epochs { get; } = [];

        public async Task RunAsync(ITelemetryContext context, CancellationToken cancellationToken)
        {
            Epochs.Add(((CollectorContext)context).Epoch);
            var run = runs[Math.Min(_next++, runs.Length - 1)];
            await run(context, cancellationToken);
        }
    }

    private sealed class Capture : ITelemetryIngress
    {
        public List<(TelemetryEvent Event, TelemetryPriority Priority)> Items { get; } = [];

        public double Pressure => 0;

        public bool TryEnqueue(TelemetryEvent telemetryEvent, TelemetryPriority priority)
        {
            Items.Add((telemetryEvent, priority));
            return true;
        }
    }

    private static Task Fail(ITelemetryContext _, CancellationToken __) => throw new InvalidOperationException("collector crashed");

    private static Task Unavailable(ITelemetryContext _, CancellationToken __) => throw new SourceUnavailableException("no access");

    [Fact]
    public async Task Failed_collector_is_restarted_with_exponential_backoff_and_new_epochs_and_gaps()
    {
        var delays = new List<TimeSpan>();
        using var cts = new CancellationTokenSource();
        var collector = new Scripted("c", Fail, Fail, Fail, (_, _) => Task.CompletedTask);
        var ingress = new Capture();
        var sup = new CollectorSupervisor(ingress, new InMemoryCheckpointStore(), new ManualTimeProvider(), delay: (d, _) =>
        {
            delays.Add(d);
            return Task.CompletedTask;
        });
        sup.Add(collector);
        await sup.RunAsync(cts.Token);

        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)], delays);
        Assert.Equal(4, collector.Epochs.Distinct().Count());
        var gaps = ingress.Items.Select(i => i.Event.Payload).OfType<CollectionGapPayload>().ToList();
        Assert.Equal(3, gaps.Count);
        Assert.All(gaps, g => Assert.Equal(CollectionGapReason.CollectorRestarted, g.Reason));
        Assert.All(ingress.Items, i => Assert.Equal(TelemetryPriority.Critical, i.Priority));
        var status = Assert.Single(sup.Snapshot());
        Assert.Equal(CollectorState.Completed, status.State);
        Assert.Equal(3, status.Restarts);
        Assert.Equal(nameof(InvalidOperationException), status.LastErrorType);
    }

    [Fact]
    public async Task Backoff_is_capped()
    {
        var delays = new List<TimeSpan>();
        var runs = Enumerable.Repeat<Func<ITelemetryContext, CancellationToken, Task>>(Fail, 12).Append((_, _) => Task.CompletedTask).ToArray();
        var sup = new CollectorSupervisor(new Capture(), new InMemoryCheckpointStore(), new ManualTimeProvider(), delay: (d, _) =>
        {
            delays.Add(d);
            return Task.CompletedTask;
        });
        sup.Add(new Scripted("c", runs));
        await sup.RunAsync(CancellationToken.None);
        Assert.Equal(TimeSpan.FromSeconds(60), delays.Max());
        Assert.Equal(12, delays.Count);
    }

    [Fact]
    public async Task Unavailable_source_waits_long_and_is_reported_without_escalation()
    {
        var delays = new List<TimeSpan>();
        var ingress = new Capture();
        var sup = new CollectorSupervisor(ingress, new InMemoryCheckpointStore(), new ManualTimeProvider(), delay: (d, _) =>
        {
            delays.Add(d);
            return Task.CompletedTask;
        });
        sup.Add(new Scripted("c", Unavailable, (_, _) => Task.CompletedTask));
        await sup.RunAsync(CancellationToken.None);

        Assert.Equal([TimeSpan.FromMinutes(5)], delays);
        var gap = Assert.IsType<CollectionGapPayload>(Assert.Single(ingress.Items).Event.Payload);
        Assert.Equal(CollectionGapReason.SourceUnavailable, gap.Reason);
    }

    [Fact]
    public async Task One_failing_collector_does_not_stop_the_others()
    {
        var healthy = new Scripted("healthy", (ctx, _) =>
        {
            ctx.Emit(new TelemetryDraft { DedupKey = "k", SourceTimeUtc = Make.Base, TimeBasis = TimeBasis.Observed, Payload = new ProcessExitedPayload() });
            return Task.CompletedTask;
        });
        var ingress = new Capture();
        var sup = new CollectorSupervisor(ingress, new InMemoryCheckpointStore(), new ManualTimeProvider(), delay: (_, _) => Task.CompletedTask);
        sup.Add(new Scripted("bad", Fail, (_, _) => Task.CompletedTask));
        sup.Add(healthy);
        await sup.RunAsync(CancellationToken.None);
        Assert.Contains(ingress.Items, i => i.Event.Provenance.CollectorId == "healthy");
    }

    [Fact]
    public async Task Cancellation_stops_the_supervisor()
    {
        using var cts = new CancellationTokenSource();
        var sup = new CollectorSupervisor(new Capture(), new InMemoryCheckpointStore(), new ManualTimeProvider());
        sup.Add(new Scripted("c", async (_, ct) => await Task.Delay(Timeout.Infinite, ct)));
        var run = sup.RunAsync(cts.Token);
        await cts.CancelAsync();
        await run;
        Assert.Equal(CollectorState.Stopped, Assert.Single(sup.Snapshot()).State);
    }

    [Fact]
    public async Task Health_reflects_collector_state()
    {
        var sup = new CollectorSupervisor(new Capture(), new InMemoryCheckpointStore(), new ManualTimeProvider());
        Assert.Equal(HealthState.Unknown, (await sup.CheckAsync(TestContext.Current.CancellationToken)).State);

        sup.Add(new Scripted("c", Fail));
        using var cts = new CancellationTokenSource();
        var run = sup.RunAsync(cts.Token);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Unhealthy, (await sup.CheckAsync(TestContext.Current.CancellationToken)).State);
        await cts.CancelAsync();
        await run;
    }

    [Fact]
    public void Collector_context_assigns_sequence_and_identity_that_collectors_cannot_forge()
    {
        var ingress = new Capture();
        var ctx = new CollectorContext(new CollectorDescriptor("c", "9", TelemetrySource.Synthetic, "m"), Guid.NewGuid(), ingress, new ManualTimeProvider(), new InMemoryCheckpointStore());
        for (var i = 0; i < 3; i++)
        {
            ctx.Emit(new TelemetryDraft { DedupKey = $"k{i}", SourceTimeUtc = Make.Base, TimeBasis = TimeBasis.Observed, Payload = new ProcessExitedPayload() });
        }

        Assert.Equal([1L, 2L, 3L], ingress.Items.Select(i => i.Event.CollectorSequence));
        Assert.All(ingress.Items, i => Assert.Equal("c", i.Event.Provenance.CollectorId));
        Assert.All(ingress.Items, i => Assert.Equal(ctx.Epoch, i.Event.CollectorEpoch));
    }
}
