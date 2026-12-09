using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;

namespace Matter.Telemetry;

public enum CollectorState
{
    NotStarted = 0,
    Running = 1,
    Backoff = 2,
    Unavailable = 3,
    Completed = 4,
    Stopped = 5,
}

public sealed record CollectorStatus(string CollectorId, CollectorState State, long Restarts, string? LastErrorType, DateTimeOffset? LastChangeUtc);

public sealed record SupervisorOptions
{
    public TimeSpan InitialBackoff { get; init; } = TimeSpan.FromSeconds(1);

    public TimeSpan MaxBackoff { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>A run at least this long counts as stable and resets the backoff.</summary>
    public TimeSpan StableRun { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Wait before probing a source that reported itself unavailable. Privilege is never escalated.</summary>
    public TimeSpan UnavailableRetry { get; init; } = TimeSpan.FromMinutes(5);
}

/// <summary>
/// Runs each collector in isolation, restarts failed collectors with exponential backoff and records every restart
/// or unavailable source as a Critical gap event. Each run gets a new epoch so a restart is visible in the data.
/// </summary>
public sealed class CollectorSupervisor : IHealthCheck
{
    private const string SupervisorId = "matter.supervisor";

    private readonly ITelemetryIngress _ingress;
    private readonly ICheckpointStore _checkpoints;
    private readonly TimeProvider _time;
    private readonly SupervisorOptions _options;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly List<ITelemetryCollector> _collectors = [];
    private readonly Dictionary<string, Status> _status = [];
    private readonly CollectorContext _ownContext;
    private readonly object _gate = new();

    public CollectorSupervisor(
        ITelemetryIngress ingress,
        ICheckpointStore checkpoints,
        TimeProvider time,
        SupervisorOptions? options = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(ingress);
        ArgumentNullException.ThrowIfNull(checkpoints);
        ArgumentNullException.ThrowIfNull(time);
        _ingress = ingress;
        _checkpoints = checkpoints;
        _time = time;
        _options = options ?? new SupervisorOptions();
        _delay = delay ?? ((d, ct) => Task.Delay(d, time, ct));
        _ownContext = new CollectorContext(
            new CollectorDescriptor(SupervisorId, "1", TelemetrySource.Pipeline, "supervisor"),
            Guid.NewGuid(),
            ingress,
            time,
            checkpoints);
    }

    public string Component => "telemetry_collectors";

    public void Add(ITelemetryCollector collector)
    {
        ArgumentNullException.ThrowIfNull(collector);
        lock (_gate)
        {
            if (_status.ContainsKey(collector.Descriptor.Id))
            {
                throw new ArgumentException("A collector with this id is already registered.", nameof(collector));
            }

            _collectors.Add(collector);
            _status[collector.Descriptor.Id] = new Status();
        }
    }

    public IReadOnlyList<CollectorStatus> Snapshot()
    {
        lock (_gate)
        {
            return [.. _status.Select(kv => new CollectorStatus(kv.Key, kv.Value.State, kv.Value.Restarts, kv.Value.LastErrorType, kv.Value.Changed))];
        }
    }

    public Task RunAsync(CancellationToken cancellationToken)
    {
        List<ITelemetryCollector> snapshot;
        lock (_gate)
        {
            snapshot = [.. _collectors];
        }

        return Task.WhenAll(snapshot.Select(c => SuperviseAsync(c, cancellationToken)));
    }

    public ValueTask<HealthReport> CheckAsync(CancellationToken cancellationToken)
    {
        var all = Snapshot();
        var running = all.Count(s => s.State == CollectorState.Running);
        var completed = all.Count(s => s.State == CollectorState.Completed);
        var notRunning = all.Count - running - completed;
        HealthState state;
        string? reason = null;
        if (all.Count == 0)
        {
            state = HealthState.Unknown;
            reason = "no collectors are registered";
        }
        else if (running + completed == 0)
        {
            state = HealthState.Unhealthy;
            reason = "no collector is running";
        }
        else if (notRunning > 0)
        {
            state = HealthState.Degraded;
            reason = $"{notRunning} of {all.Count} collectors are not running";
        }
        else
        {
            state = HealthState.Healthy;
        }

        return ValueTask.FromResult(new HealthReport
        {
            Component = Component,
            State = state,
            Reason = reason,
            ObservedAtUtc = _time.GetUtcNow(),
            Counters = new Dictionary<string, long>
            {
                ["collectors"] = all.Count,
                ["running"] = running,
                ["not_running"] = notRunning,
                ["restarts"] = all.Sum(s => s.Restarts),
            },
        });
    }

    private async Task SuperviseAsync(ITelemetryCollector collector, CancellationToken ct)
    {
        var id = collector.Descriptor.Id;
        var attempt = 0;
        DateTimeOffset? gapStart = null;
        var gapReason = CollectionGapReason.CollectorRestarted;
        var firstStart = true;

        while (!ct.IsCancellationRequested)
        {
            var started = _time.GetUtcNow();
            if (!firstStart && gapStart is { } start)
            {
                EmitGap(gapReason, id, start, started);
            }

            firstStart = false;
            var context = new CollectorContext(collector.Descriptor, Guid.NewGuid(), _ingress, _time, _checkpoints);
            Set(id, CollectorState.Running, null, restart: false);
            TimeSpan wait;
            try
            {
                await collector.RunAsync(context, ct).ConfigureAwait(false);
                Set(id, CollectorState.Completed, null, restart: false);
                return;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                Set(id, CollectorState.Stopped, null, restart: false);
                return;
            }
            catch (SourceUnavailableException ex)
            {
                gapStart = _time.GetUtcNow();
                gapReason = CollectionGapReason.SourceUnavailable;
                Set(id, CollectorState.Unavailable, ex.GetType().Name, restart: true);
                wait = _options.UnavailableRetry;
            }
#pragma warning disable CA1031 // A collector bug or OS error must not take down other collectors; the failure is recorded, reported as a gap and retried with backoff.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                var ran = _time.GetUtcNow() - started;
                attempt = ran >= _options.StableRun ? 0 : attempt + 1;
                gapStart = _time.GetUtcNow();
                gapReason = CollectionGapReason.CollectorRestarted;
                Set(id, CollectorState.Backoff, ex.GetType().Name, restart: true);
                var factor = Math.Pow(2, Math.Min(attempt - 1, 20));
                wait = TimeSpan.FromTicks((long)Math.Min(_options.MaxBackoff.Ticks, _options.InitialBackoff.Ticks * factor));
            }

            try
            {
                await _delay(wait, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                Set(id, CollectorState.Stopped, null, restart: false);
                return;
            }
        }

        Set(id, CollectorState.Stopped, null, restart: false);
    }

    private void EmitGap(CollectionGapReason reason, string collectorId, DateTimeOffset start, DateTimeOffset end)
    {
        _ownContext.Emit(new TelemetryDraft
        {
            DedupKey = $"gap:{reason}:{collectorId}:{Guid.NewGuid():N}",
            SourceTimeUtc = end,
            TimeBasis = TimeBasis.Observed,
            Payload = new CollectionGapPayload
            {
                Reason = reason,
                AffectedCollectorId = collectorId,
                GapStartUtc = start,
                GapEndUtc = end,
            },
        });
    }

    private void Set(string id, CollectorState state, string? errorType, bool restart)
    {
        lock (_gate)
        {
            var s = _status[id];
            s.State = state;
            s.Changed = _time.GetUtcNow();
            if (errorType is not null)
            {
                s.LastErrorType = errorType;
            }

            if (restart)
            {
                s.Restarts++;
            }
        }
    }

    private sealed class Status
    {
        public CollectorState State { get; set; }

        public long Restarts { get; set; }

        public string? LastErrorType { get; set; }

        public DateTimeOffset? Changed { get; set; }
    }
}
