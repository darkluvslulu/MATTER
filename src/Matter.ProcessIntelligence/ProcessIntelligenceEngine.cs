using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;

namespace Matter.ProcessIntelligence;

/// <summary>Requests asynchronous metadata for a process. Must never block: it is called while process events are applied.</summary>
public interface IEnrichmentScheduler
{
    /// <summary>Returns false if the request was dropped (queue full).</summary>
    bool TrySchedule(ProcessIdentity identity, string? imagePath);
}

/// <summary>Counters describing the engine. Losses are visible here, never silent.</summary>
public sealed record ProcessIntelligenceDiagnostics
{
    public int TrackedRunning { get; init; }

    public int TrackedExited { get; init; }

    public int WaitingChildren { get; init; }

    public int PendingExits { get; init; }

    public long EventsApplied { get; init; }

    public long StartsApplied { get; init; }

    public long ExitsApplied { get; init; }

    public long EnrichmentsApplied { get; init; }

    public long DuplicateEvents { get; init; }

    public long RejectedMissingSubject { get; init; }

    public long DroppedProcessLimit { get; init; }

    public long DroppedChildLinks { get; init; }

    public long InferredExits { get; init; }

    public long ExitsBeforeStart { get; init; }

    public long ParentsResolved { get; init; }

    public long ParentsNotObserved { get; init; }

    public long ParentsPidReused { get; init; }

    public long LateParentLinks { get; init; }

    public long ImageConflicts { get; init; }

    public long ExitedEvicted { get; init; }

    public long EnrichmentsDropped { get; init; }

    public long WaitingChildrenEvicted { get; init; }

    public long PendingExitsEvicted { get; init; }
}

/// <summary>
/// Maintains who is running, who started whom and what is known about each process, from telemetry events.
/// Identity is process id plus start time, never the id alone. State is bounded in every dimension. Applying an
/// event is idempotent and tolerant of duplicates, late and out-of-order delivery. The engine only records facts;
/// it never terminates, suspends or otherwise acts on a process.
/// </summary>
public sealed class ProcessIntelligenceEngine
{
    private readonly object _gate = new();
    private readonly ProcessIntelligenceOptions _options;
    private readonly TimeProvider _time;
    private readonly IEnrichmentScheduler? _scheduler;

    private readonly Dictionary<ProcessIdentity, Entry> _entries = [];
    private readonly Dictionary<int, ProcessIdentity> _pidIndex = [];
    private readonly Queue<(ProcessIdentity Id, DateTimeOffset RecordedAt)> _exitedOrder = new();
    private readonly Dictionary<int, List<ProcessIdentity>> _waiting = [];
    private readonly Queue<(int ParentPid, ProcessIdentity Child)> _waitingOrder = new();
    private readonly Dictionary<ProcessIdentity, DateTimeOffset> _pendingExits = [];
    private readonly Queue<ProcessIdentity> _pendingExitOrder = new();
    private int _running;
    private int _exited;
    private int _waitingCount;
    private Counters _c;

    public ProcessIntelligenceEngine(ProcessIntelligenceOptions? options = null, TimeProvider? time = null, IEnrichmentScheduler? scheduler = null)
    {
        _options = options ?? new ProcessIntelligenceOptions();
        _options.Validate();
        _time = time ?? TimeProvider.System;
        _scheduler = scheduler;
    }

    public ProcessIntelligenceOptions Options => _options;

    /// <summary>Applies one validated event. Events that are not about processes are ignored. Does not throw for well-formed input.</summary>
    public void Apply(ProcessedTelemetry processed)
    {
        ArgumentNullException.ThrowIfNull(processed);
        var evt = processed.Event;
        lock (_gate)
        {
            switch (evt.Payload)
            {
                case ProcessStartedPayload started when evt.Subject is { } subject:
                    _c.Events++;
                    ApplyStart(subject, started, evt.SourceTimeUtc);
                    break;
                case ProcessExitedPayload when evt.Subject is { } subject:
                    _c.Events++;
                    ApplyExit(subject, evt.SourceTimeUtc);
                    break;
                case ProcessEnrichedPayload enriched when evt.Subject is { } subject:
                    _c.Events++;
                    ApplyEnriched(subject, enriched, evt.SourceTimeUtc);
                    break;
                case ProcessStartedPayload or ProcessExitedPayload or ProcessEnrichedPayload:
                    _c.RejectedMissingSubject++;
                    break;
                default:
                    break;
            }

            Prune();
        }
    }

    public ProcessView? TryGet(ProcessIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        lock (_gate)
        {
            return _entries.TryGetValue(identity, out var e) ? ToView(e) : null;
        }
    }

    /// <summary>The newest process known to hold this id. It may have exited; check <see cref="ProcessView.IsRunning"/>.</summary>
    public ProcessView? FindByProcessId(int processId)
    {
        lock (_gate)
        {
            return _pidIndex.TryGetValue(processId, out var id) && _entries.TryGetValue(id, out var e) ? ToView(e) : null;
        }
    }

    public IReadOnlyList<ProcessView> GetChildren(ProcessIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        lock (_gate)
        {
            if (!_entries.TryGetValue(identity, out var parent))
            {
                return [];
            }

            var list = new List<ProcessView>(parent.Children.Count);
            foreach (var childId in parent.Children)
            {
                if (_entries.TryGetValue(childId, out var child))
                {
                    list.Add(ToView(child));
                }
            }

            return list;
        }
    }

    public ProcessAncestry? GetAncestry(ProcessIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        lock (_gate)
        {
            if (!_entries.TryGetValue(identity, out var current))
            {
                return null;
            }

            var chain = new List<ProcessView>();
            var seen = new HashSet<ProcessIdentity>();
            while (true)
            {
                if (!seen.Add(current.Identity))
                {
                    return new ProcessAncestry(chain, AncestryEnd.CycleDetected);
                }

                chain.Add(ToView(current));
                if (chain.Count >= _options.MaxAncestryDepth)
                {
                    return new ProcessAncestry(chain, current.Parent is null ? EndFor(current.Resolution) : AncestryEnd.DepthLimit);
                }

                if (current.Parent is not { } parentId)
                {
                    return new ProcessAncestry(chain, EndFor(current.Resolution));
                }

                if (!_entries.TryGetValue(parentId, out var parent))
                {
                    return new ProcessAncestry(chain, AncestryEnd.AncestorNotRetained);
                }

                current = parent;
            }
        }
    }

    public ProcessIntelligenceDiagnostics GetDiagnostics()
    {
        lock (_gate)
        {
            return new ProcessIntelligenceDiagnostics
            {
                TrackedRunning = _running,
                TrackedExited = _exited,
                WaitingChildren = _waitingCount,
                PendingExits = _pendingExits.Count,
                EventsApplied = _c.Events,
                StartsApplied = _c.Starts,
                ExitsApplied = _c.Exits,
                EnrichmentsApplied = _c.Enrichments,
                DuplicateEvents = _c.Duplicates,
                RejectedMissingSubject = _c.RejectedMissingSubject,
                DroppedProcessLimit = _c.DroppedProcessLimit,
                DroppedChildLinks = _c.DroppedChildLinks,
                InferredExits = _c.InferredExits,
                ExitsBeforeStart = _c.ExitsBeforeStart,
                ParentsResolved = _c.ParentsResolved,
                ParentsNotObserved = _c.ParentsNotObserved,
                ParentsPidReused = _c.ParentsPidReused,
                LateParentLinks = _c.LateParentLinks,
                ImageConflicts = _c.ImageConflicts,
                ExitedEvicted = _c.ExitedEvicted,
                EnrichmentsDropped = _c.EnrichmentsDropped,
                WaitingChildrenEvicted = _c.WaitingEvicted,
                PendingExitsEvicted = _c.PendingExitsEvicted,
            };
        }
    }

    /// <summary>Records that the scheduler could not accept a request made outside <see cref="Apply"/>.</summary>
    internal void NoteEnrichmentDropped()
    {
        lock (_gate)
        {
            _c.EnrichmentsDropped++;
        }
    }

    private static AncestryEnd EndFor(ParentResolution r) => r switch
    {
        ParentResolution.NotObserved => AncestryEnd.ParentNotObserved,
        ParentResolution.PidReused => AncestryEnd.ParentPidReused,
        _ => AncestryEnd.Root,
    };

    private void ApplyStart(ProcessIdentity id, ProcessStartedPayload payload, DateTimeOffset sourceTime)
    {
        if (_entries.TryGetValue(id, out var existing))
        {
            // Duplicate or a later, richer observation of a process we already know. Never creates a second entry.
            _c.Duplicates++;
            if (existing.ImagePath is null && payload.ImagePath is not null)
            {
                existing.ImagePath = payload.ImagePath;
                existing.FirstSeenImagePath = payload.ImagePath;
            }
            else if (payload.ImagePath is not null)
            {
                NoteImage(existing, payload.ImagePath, null, sourceTime);
            }

            if (existing.Origin == ProcessOrigin.FirstSeenViaEnrichment)
            {
                existing.Origin = payload.IsBaseline ? ProcessOrigin.Baseline : ProcessOrigin.Discovered;
                existing.ReportedParentPid = payload.ParentProcessId;
                ResolveParent(existing);
                LinkWaitingChildren(existing);
            }

            return;
        }

        _c.Starts++;
        var entry = new Entry(id)
        {
            ImagePath = payload.ImagePath,
            FirstSeenImagePath = payload.ImagePath,
            ReportedParentPid = payload.ParentProcessId,
            Origin = payload.IsBaseline ? ProcessOrigin.Baseline : ProcessOrigin.Discovered,
        };

        if (!Admit(entry))
        {
            return;
        }

        ResolveParent(entry);
        LinkWaitingChildren(entry);
        ScheduleEnrichment(entry);
    }

    /// <summary>Adds an entry to the table and the id index, inferring exits caused by id reuse. Returns false if over the limit.</summary>
    private bool Admit(Entry entry)
    {
        var id = entry.Identity;
        var isPendingExit = _pendingExits.Remove(id, out var pendingExitTime);

        if (_pidIndex.TryGetValue(id.ProcessId, out var holderId) && _entries.TryGetValue(holderId, out var holder))
        {
            if (holder.Identity.StartTimeUtc < id.StartTimeUtc)
            {
                if (holder.Exit == ExitKind.NotExited)
                {
                    MarkExited(holder, id.StartTimeUtc, ExitKind.Inferred);
                    _c.InferredExits++;
                }

                _pidIndex[id.ProcessId] = id;
            }
            else
            {
                // An older process of the same id arrived after a newer one. The newer id holder proves it is gone.
                entry.Exit = ExitKind.Inferred;
                entry.ExitedAt = holder.Identity.StartTimeUtc;
                _c.InferredExits++;
            }
        }
        else
        {
            _pidIndex[id.ProcessId] = id;
        }

        if (entry.Exit == ExitKind.NotExited && isPendingExit)
        {
            entry.Exit = ExitKind.Observed;
            entry.ExitedAt = pendingExitTime;
            _c.ExitsBeforeStart++;
        }

        if (entry.Exit == ExitKind.NotExited && _running >= _options.MaxTrackedProcesses)
        {
            _c.DroppedProcessLimit++;
            if (_pidIndex.TryGetValue(id.ProcessId, out var idx) && idx == id)
            {
                _pidIndex.Remove(id.ProcessId);
            }

            return false;
        }

        _entries[id] = entry;
        if (entry.Exit == ExitKind.NotExited)
        {
            _running++;
        }
        else
        {
            _exited++;
            entry.ExitRecordedAt = _time.GetUtcNow();
            _exitedOrder.Enqueue((id, entry.ExitRecordedAt));
        }

        return true;
    }

    private void ApplyExit(ProcessIdentity id, DateTimeOffset sourceTime)
    {
        _c.Exits++;
        if (!_entries.TryGetValue(id, out var entry))
        {
            // The exit came before (or without) the start. Remember it briefly so a late start is not shown as running.
            if (_options.MaxPendingExits > 0 && _pendingExits.TryAdd(id, sourceTime))
            {
                _pendingExitOrder.Enqueue(id);
                while (_pendingExits.Count > _options.MaxPendingExits && _pendingExitOrder.TryDequeue(out var old))
                {
                    if (_pendingExits.Remove(old))
                    {
                        _c.PendingExitsEvicted++;
                    }
                }
            }

            return;
        }

        if (entry.Exit != ExitKind.NotExited)
        {
            _c.Duplicates++;
            if (entry.Exit == ExitKind.Inferred)
            {
                // A real exit report outranks an inference.
                entry.Exit = ExitKind.Observed;
                entry.ExitedAt = sourceTime;
            }

            return;
        }

        MarkExited(entry, sourceTime, ExitKind.Observed);
    }

    private void ApplyEnriched(ProcessIdentity id, ProcessEnrichedPayload payload, DateTimeOffset sourceTime)
    {
        _c.Enrichments++;
        if (!_entries.TryGetValue(id, out var entry))
        {
            entry = new Entry(id) { Origin = ProcessOrigin.FirstSeenViaEnrichment };
            if (!Admit(entry))
            {
                return;
            }
        }

        if (entry.Metadata is not null)
        {
            _c.Duplicates++;
        }

        entry.Metadata = payload;
        entry.Enrichment = EnrichmentStatus.Completed;
        if (payload.ImagePathState == MetadataState.Available)
        {
            if (entry.ImagePath is null)
            {
                entry.ImagePath = payload.ImagePath;
                entry.FirstSeenImagePath = payload.ImagePath;
            }
            else
            {
                NoteImage(entry, payload.ImagePath, null, sourceTime);
            }
        }

        if (payload.Hash.State == MetadataState.Available && payload.Hash.Sha256 is not null)
        {
            NoteImage(entry, null, payload.Hash.Sha256, sourceTime);
        }
    }

    private void NoteImage(Entry entry, string? path, string? sha256, DateTimeOffset at)
    {
        if (path is not null && entry.FirstSeenImagePath is not null
            && !string.Equals(path, entry.FirstSeenImagePath, StringComparison.OrdinalIgnoreCase))
        {
            AddConflict(entry, new ImageConflict(at, ImageConflictKind.PathDiffers, entry.FirstSeenImagePath, path));
        }

        if (sha256 is not null)
        {
            if (entry.FirstSeenSha256 is null)
            {
                entry.FirstSeenSha256 = sha256;
            }
            else if (!string.Equals(sha256, entry.FirstSeenSha256, StringComparison.Ordinal))
            {
                AddConflict(entry, new ImageConflict(at, ImageConflictKind.HashDiffers, entry.FirstSeenSha256, sha256));
            }
        }
    }

    private void AddConflict(Entry entry, ImageConflict conflict)
    {
        _c.ImageConflicts++;
        if (entry.Conflicts.Count < _options.MaxImageConflictsPerProcess && !entry.Conflicts.Contains(conflict))
        {
            entry.Conflicts.Add(conflict);
        }
    }

    private void MarkExited(Entry entry, DateTimeOffset at, ExitKind kind)
    {
        if (entry.Exit == ExitKind.NotExited)
        {
            _running--;
            _exited++;
        }

        entry.Exit = kind;
        entry.ExitedAt = at;
        entry.ExitRecordedAt = _time.GetUtcNow();
        _exitedOrder.Enqueue((entry.Identity, entry.ExitRecordedAt));
    }

    private void ScheduleEnrichment(Entry entry)
    {
        if (_scheduler is null || entry.Exit != ExitKind.NotExited)
        {
            return;
        }

        if (entry.Origin == ProcessOrigin.Baseline && !_options.EnrichBaseline)
        {
            return;
        }

        if (_scheduler.TrySchedule(entry.Identity, entry.ImagePath))
        {
            entry.Enrichment = EnrichmentStatus.Scheduled;
        }
        else
        {
            entry.Enrichment = EnrichmentStatus.Dropped;
            _c.EnrichmentsDropped++;
        }
    }

    private void ResolveParent(Entry child)
    {
        var id = child.Identity;
        if (child.ReportedParentPid is not { } ppid || ppid <= 0 || ppid == id.ProcessId)
        {
            child.Resolution = ParentResolution.NoParentReported;
            return;
        }

        if (_pidIndex.TryGetValue(ppid, out var holderId) && _entries.TryGetValue(holderId, out var holder))
        {
            if (holder.Identity.StartTimeUtc > id.StartTimeUtc)
            {
                child.Resolution = ParentResolution.PidReused;
                _c.ParentsPidReused++;
                return;
            }

            // A holder that exited before the child existed cannot have created it. Exit times from snapshot
            // sources are observation times (never earlier than the real exit), so this check can only reject
            // a link that is certainly wrong.
            if (holder.Exit != ExitKind.NotExited && holder.ExitedAt is { } exitedAt && exitedAt < id.StartTimeUtc)
            {
                child.Resolution = ParentResolution.NotObserved;
                _c.ParentsNotObserved++;
                return;
            }

            Link(child, holder);
            return;
        }

        child.Resolution = ParentResolution.NotObserved;
        _c.ParentsNotObserved++;
        Wait(ppid, id);
    }

    private void Link(Entry child, Entry parent)
    {
        child.Parent = parent.Identity;
        child.Resolution = ParentResolution.Resolved;
        _c.ParentsResolved++;
        if (parent.Children.Count < _options.MaxChildrenPerProcess)
        {
            parent.Children.Add(child.Identity);
        }
        else
        {
            parent.DroppedChildLinks++;
            _c.DroppedChildLinks++;
        }
    }

    private void Wait(int parentPid, ProcessIdentity child)
    {
        if (_options.MaxWaitingChildren == 0)
        {
            return;
        }

        if (!_waiting.TryGetValue(parentPid, out var list))
        {
            list = [];
            _waiting[parentPid] = list;
        }

        list.Add(child);
        _waitingOrder.Enqueue((parentPid, child));
        _waitingCount++;
        while (_waitingCount > _options.MaxWaitingChildren && _waitingOrder.TryDequeue(out var old))
        {
            if (RemoveWaiting(old.ParentPid, old.Child))
            {
                _c.WaitingEvicted++;
            }
        }
    }

    private bool RemoveWaiting(int parentPid, ProcessIdentity child)
    {
        if (_waiting.TryGetValue(parentPid, out var list) && list.Remove(child))
        {
            _waitingCount--;
            if (list.Count == 0)
            {
                _waiting.Remove(parentPid);
            }

            return true;
        }

        return false;
    }

    /// <summary>A new process may be the parent of children that arrived first.</summary>
    private void LinkWaitingChildren(Entry parent)
    {
        if (!_waiting.TryGetValue(parent.Identity.ProcessId, out var list))
        {
            return;
        }

        foreach (var childId in list.ToArray())
        {
            if (childId.StartTimeUtc < parent.Identity.StartTimeUtc || !_entries.TryGetValue(childId, out var child))
            {
                continue;
            }

            RemoveWaiting(parent.Identity.ProcessId, childId);
            if (child.Resolution == ParentResolution.NotObserved && child.Parent is null)
            {
                _c.ParentsNotObserved--;
                _c.LateParentLinks++;
                Link(child, parent);
            }
        }
    }

    private void Prune()
    {
        var now = _time.GetUtcNow();
        while (_exitedOrder.TryPeek(out var head))
        {
            var tooMany = _exited > _options.MaxExitedProcesses;
            var tooOld = now - head.RecordedAt >= _options.ExitedRetention;
            if (!tooMany && !tooOld)
            {
                break;
            }

            _exitedOrder.Dequeue();
            if (_entries.TryGetValue(head.Id, out var e) && e.Exit != ExitKind.NotExited && e.ExitRecordedAt == head.RecordedAt)
            {
                _entries.Remove(head.Id);
                _exited--;
                _c.ExitedEvicted++;
                if (_pidIndex.TryGetValue(head.Id.ProcessId, out var idx) && idx == head.Id)
                {
                    _pidIndex.Remove(head.Id.ProcessId);
                }
            }
        }
    }

    private static ProcessView ToView(Entry e) => new()
    {
        Identity = e.Identity,
        ReportedParentProcessId = e.ReportedParentPid,
        Parent = e.Parent,
        ParentResolution = e.Resolution,
        ImagePath = e.ImagePath,
        Origin = e.Origin,
        Exit = e.Exit,
        ExitedAtUtc = e.ExitedAt,
        Metadata = e.Metadata,
        Enrichment = e.Enrichment,
        ImageConflicts = [.. e.Conflicts],
        ChildCount = e.Children.Count,
        DroppedChildLinks = e.DroppedChildLinks,
    };

    private sealed class Entry(ProcessIdentity identity)
    {
        public ProcessIdentity Identity { get; } = identity;

        public int? ReportedParentPid { get; set; }

        public ProcessIdentity? Parent { get; set; }

        public ParentResolution Resolution { get; set; }

        public string? ImagePath { get; set; }

        public string? FirstSeenImagePath { get; set; }

        public string? FirstSeenSha256 { get; set; }

        public ProcessOrigin Origin { get; set; }

        public ExitKind Exit { get; set; }

        public DateTimeOffset? ExitedAt { get; set; }

        public DateTimeOffset ExitRecordedAt { get; set; }

        public ProcessEnrichedPayload? Metadata { get; set; }

        public EnrichmentStatus Enrichment { get; set; }

        public List<ImageConflict> Conflicts { get; } = [];

        public List<ProcessIdentity> Children { get; } = [];

        public int DroppedChildLinks { get; set; }
    }

    private struct Counters
    {
        public long Events;
        public long Starts;
        public long Exits;
        public long Enrichments;
        public long Duplicates;
        public long RejectedMissingSubject;
        public long DroppedProcessLimit;
        public long DroppedChildLinks;
        public long InferredExits;
        public long ExitsBeforeStart;
        public long ParentsResolved;
        public long ParentsNotObserved;
        public long ParentsPidReused;
        public long LateParentLinks;
        public long ImageConflicts;
        public long ExitedEvicted;
        public long EnrichmentsDropped;
        public long WaitingEvicted;
        public long PendingExitsEvicted;
    }
}

/// <summary>
/// Feeds process intelligence from the telemetry pipeline's sink position. Events are applied only after the inner
/// sink has durably accepted them, so the in-memory view never runs ahead of storage. Application is idempotent, so
/// pipeline retries are harmless.
/// </summary>
public sealed class ProcessIntelligenceSink : Matter.Telemetry.ITelemetrySink
{
    private readonly Matter.Telemetry.ITelemetrySink _inner;
    private readonly ProcessIntelligenceEngine _engine;

    public ProcessIntelligenceSink(Matter.Telemetry.ITelemetrySink inner, ProcessIntelligenceEngine engine)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(engine);
        _inner = inner;
        _engine = engine;
    }

    public async ValueTask<Matter.Core.Result> WriteBatchAsync(IReadOnlyList<ProcessedTelemetry> batch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var result = await _inner.WriteBatchAsync(batch, cancellationToken).ConfigureAwait(false);
        if (result.IsSuccess)
        {
            foreach (var item in batch)
            {
                _engine.Apply(item);
            }
        }

        return result;
    }
}
