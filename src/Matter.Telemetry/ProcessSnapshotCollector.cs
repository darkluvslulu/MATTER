using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;

namespace Matter.Telemetry;

/// <summary>One process as seen in a snapshot. Command lines and environment are deliberately not part of it.</summary>
public sealed record ProcessSnapshotEntry(int ProcessId, DateTimeOffset StartTimeUtc, int? ParentProcessId, string? ImagePath);

public sealed record ProcessSnapshot(IReadOnlyList<ProcessSnapshotEntry> Processes, int Unreadable);

public interface IProcessEnumerator
{
    ProcessSnapshot Capture();
}

public sealed record ProcessSnapshotOptions
{
    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(2);

    public TimeSpan MaxInterval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Pressure at or above which polling slows down.</summary>
    public double SlowdownPressure { get; init; } = 0.8;

    public bool IncludeImagePath { get; init; } = true;

    /// <summary>Cap on events emitted from one snapshot diff, so a mass change cannot flood the pipeline.</summary>
    public int MaxEventsPerPoll { get; init; } = 2000;

    /// <summary>
    /// Emit the first snapshot as baseline start events (marked <c>IsBaseline</c>) instead of only recording it.
    /// Process intelligence needs this to know the parents of processes that were already running.
    /// </summary>
    public bool EmitBaseline { get; init; }
}

/// <summary>
/// Collects process start and exit by diffing periodic snapshots. Process identity is PID plus start time, so PID
/// reuse is not confused with the same process. Known limitation: processes that start and exit between two
/// snapshots are never observed; this collector is a baseline, not a complete process-creation record.
/// </summary>
public sealed class ProcessSnapshotCollector : ITelemetryCollector
{
    private readonly IProcessEnumerator _enumerator;
    private readonly ProcessSnapshotOptions _options;
    private Dictionary<ProcessIdentity, ProcessSnapshotEntry>? _previous;

    public ProcessSnapshotCollector(IProcessEnumerator enumerator, ProcessSnapshotOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(enumerator);
        _enumerator = enumerator;
        _options = options ?? new ProcessSnapshotOptions();
    }

    public CollectorDescriptor Descriptor { get; } = new("process_snapshot", "1", TelemetrySource.ProcessSnapshot, "process_snapshot_diff");

    public async Task RunAsync(ITelemetryContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var interval = _options.Interval;
        while (!cancellationToken.IsCancellationRequested)
        {
            Poll(context);
            interval = context.Pressure >= _options.SlowdownPressure
                ? TimeSpan.FromTicks(Math.Min(_options.MaxInterval.Ticks, interval.Ticks * 2))
                : _options.Interval;
            await Task.Delay(interval, context.Time, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>One snapshot and diff. The first call only records a baseline and emits nothing.</summary>
    public int Poll(ITelemetryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var snapshot = _enumerator.Capture();
        var now = context.Time.GetUtcNow();
        var current = new Dictionary<ProcessIdentity, ProcessSnapshotEntry>(snapshot.Processes.Count);
        foreach (var p in snapshot.Processes)
        {
            current[new ProcessIdentity { ProcessId = p.ProcessId, StartTimeUtc = p.StartTimeUtc }] = p;
        }

        var emitted = 0;
        var deferredStarts = new List<ProcessIdentity>();
        var deferredExits = new Dictionary<ProcessIdentity, ProcessSnapshotEntry>();
        var baseline = _previous is null && _options.EmitBaseline;
        if (_previous is not null || baseline)
        {
            _previous ??= [];
            foreach (var (id, entry) in current)
            {
                if (_previous.ContainsKey(id))
                {
                    continue;
                }

                if (emitted >= _options.MaxEventsPerPoll)
                {
                    // Not reported this poll: leave it out of the remembered snapshot so the next poll reports it.
                    deferredStarts.Add(id);
                    continue;
                }

                context.Emit(new TelemetryDraft
                {
                    DedupKey = $"proc:start:{id.ProcessId}:{id.StartTimeUtc.UtcTicks}",
                    SourceTimeUtc = id.StartTimeUtc,
                    TimeBasis = TimeBasis.ReportedFact,
                    Subject = id,
                    Payload = new ProcessStartedPayload
                    {
                        ImagePath = _options.IncludeImagePath ? entry.ImagePath : null,
                        ParentProcessId = entry.ParentProcessId,
                        Parent = ResolveParent(entry, id, current),
                        IsBaseline = baseline,
                    },
                });
                emitted++;
            }

            foreach (var (id, previousEntry) in _previous)
            {
                if (current.ContainsKey(id))
                {
                    continue;
                }

                if (emitted >= _options.MaxEventsPerPoll)
                {
                    // Keep it remembered so its exit is reported on the next poll.
                    deferredExits[id] = previousEntry;
                    continue;
                }

                context.Emit(new TelemetryDraft
                {
                    DedupKey = $"proc:exit:{id.ProcessId}:{id.StartTimeUtc.UtcTicks}",
                    SourceTimeUtc = now,
                    TimeBasis = TimeBasis.Observed,
                    Subject = id,
                    Payload = new ProcessExitedPayload(),
                });
                emitted++;
            }
        }

        foreach (var id in deferredStarts)
        {
            current.Remove(id);
        }

        foreach (var (id, entry) in deferredExits)
        {
            current[id] = entry;
        }

        _previous = current;
        return emitted;
    }

    private static ProcessIdentity? ResolveParent(ProcessSnapshotEntry child, ProcessIdentity childId, Dictionary<ProcessIdentity, ProcessSnapshotEntry> current)
    {
        // A parent PID may be stale or reused. Accept a parent only if a process with that PID exists in the same
        // snapshot and started no later than the child; otherwise the ancestry is unknown, not guessed.
        if (child.ParentProcessId is not { } ppid)
        {
            return null;
        }

        foreach (var (id, _) in current)
        {
            if (id.ProcessId == ppid && id.StartTimeUtc <= childId.StartTimeUtc)
            {
                return id;
            }
        }

        return null;
    }
}
