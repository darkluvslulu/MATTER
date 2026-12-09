using System;
using System.Collections.Generic;
using System.Linq;
using Matter.Contracts;

namespace Matter.Detection;

public enum TransitionOutcome
{
    Applied = 0,
    NotFound = 1,
    NotAllowed = 2,
    ReasonRequired = 3,
    InvalidActor = 4,
    NoteTooLong = 5,
    HistoryFull = 6,
}

internal enum RaiseOutcome
{
    Created,
    Merged,
    Suppressed,
    Dropped,
}

/// <summary>
/// Owns alerts: creation, deduplication, lifecycle and retention. Not thread-safe; the engine serialises access.
/// Time here is event time (the watermark), so behaviour is repeatable.
/// </summary>
internal sealed class AlertManager
{
    private static readonly Dictionary<AlertState, AlertState[]> Allowed = new()
    {
        [AlertState.Open] = [AlertState.Acknowledged, AlertState.Dismissed, AlertState.Resolved],
        [AlertState.Acknowledged] = [AlertState.Dismissed, AlertState.Resolved],
        [AlertState.Dismissed] = [AlertState.Open],
        [AlertState.Resolved] = [AlertState.Open],
        [AlertState.Expired] = [],
    };

    private readonly DetectionOptions _options;
    private readonly Dictionary<string, Entry> _byId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Entry> _latestByKey = new(StringComparer.Ordinal);
    private long _sequence;
    private DateTimeOffset _lastSweep = DateTimeOffset.MinValue;

    public AlertManager(DetectionOptions options) => _options = options;

    public long Created { get; private set; }

    public long Merged { get; private set; }

    public long Suppressed { get; private set; }

    public long Dropped { get; private set; }

    public long Expired { get; private set; }

    public long EvictedClosed { get; private set; }

    public long Removed { get; private set; }

    public int Count => _byId.Count;

    public int CountIn(AlertState state) => _byId.Values.Count(e => e.State == state);

    public (RaiseOutcome Outcome, string? AlertId) Raise(
        string ruleId,
        Version ruleVersion,
        string fingerprint,
        RuleMaturity maturity,
        Finding finding,
        int score,
        IReadOnlyList<TelemetryEvent> events,
        int workUnits,
        DateTimeOffset time,
        string engineVersion,
        int apiVersion)
    {
        var key = ruleId + "|" + finding.DedupKey;
        var ids = events.Select(e => e.EventId).Distinct().ToList();
        var collectors = events.Select(e => new CollectorReference(e.Provenance.CollectorId, e.Provenance.CollectorVersion, e.Provenance.Source, e.Provenance.Mechanism)).Distinct().ToList();
        var synthetic = events.Any(e => e.Provenance.Source == TelemetrySource.Synthetic);

        if (_latestByKey.TryGetValue(key, out var existing) && time - existing.LastSeen <= _options.DedupWindow)
        {
            if (existing.State is AlertState.Open or AlertState.Acknowledged)
            {
                existing.Occurrences++;
                existing.LastSeen = time > existing.LastSeen ? time : existing.LastSeen;
                existing.FirstSeen = time < existing.FirstSeen ? time : existing.FirstSeen;
                if (score > existing.Score)
                {
                    existing.Score = score;
                    existing.Severity = finding.Severity;
                    existing.Confidence = finding.Confidence;
                    existing.Summary = finding.Summary;
                    existing.Evidence = finding.Evidence;
                    existing.Notes = finding.DataQualityNotes;
                    existing.Subject = finding.Subject ?? existing.Subject;
                }

                MergeProvenance(existing, ids, collectors, synthetic, workUnits, time);
                Merged++;
                return (RaiseOutcome.Merged, existing.AlertId);
            }

            if (existing.State == AlertState.Dismissed)
            {
                existing.Suppressed++;
                existing.LastSeen = time > existing.LastSeen ? time : existing.LastSeen;
                Suppressed++;
                return (RaiseOutcome.Suppressed, existing.AlertId);
            }
        }

        if (_byId.Count >= _options.MaxAlerts && !EvictOneClosed())
        {
            Dropped++;
            return (RaiseOutcome.Dropped, null);
        }

        var seq = ++_sequence;
        var entry = new Entry
        {
            AlertId = $"ALERT-{seq:D8}",
            Sequence = seq,
            DedupKey = key,
            State = AlertState.Open,
            Severity = finding.Severity,
            Confidence = finding.Confidence,
            Score = score,
            Summary = finding.Summary,
            Evidence = finding.Evidence,
            Notes = finding.DataQualityNotes,
            Subject = finding.Subject,
            FirstSeen = time,
            LastSeen = time,
            Occurrences = 1,
            RuleId = ruleId,
            RuleVersion = ruleVersion,
            Fingerprint = fingerprint,
            Maturity = maturity,
            EngineVersion = engineVersion,
            ApiVersion = apiVersion,
            EventIds = ids,
            Collectors = collectors,
            Synthetic = synthetic,
            WorkUnits = workUnits,
            EvaluatedAt = time,
        };
        _byId[entry.AlertId] = entry;
        _latestByKey[key] = entry;
        Created++;
        return (RaiseOutcome.Created, entry.AlertId);
    }

    public Alert? Get(string alertId) => _byId.TryGetValue(alertId, out var e) ? Snapshot(e) : null;

    public IReadOnlyList<Alert> List(AlertState? state, string? ruleId) =>
        [.. _byId.Values.Where(e => (state is null || e.State == state) && (ruleId is null || e.RuleId == ruleId)).OrderBy(e => e.Sequence).Select(Snapshot)];

    public TransitionOutcome Transition(string alertId, AlertState target, string actor, string? note, DismissReason? reason, DateTimeOffset now)
    {
        if (!_byId.TryGetValue(alertId, out var e))
        {
            return TransitionOutcome.NotFound;
        }

        if (string.IsNullOrWhiteSpace(actor) || actor.Length > 128)
        {
            return TransitionOutcome.InvalidActor;
        }

        if (note is not null && note.Length > _options.MaxTextLength)
        {
            return TransitionOutcome.NoteTooLong;
        }

        if (!Allowed[e.State].Contains(target))
        {
            return TransitionOutcome.NotAllowed;
        }

        if (target == AlertState.Dismissed && reason is null)
        {
            return TransitionOutcome.ReasonRequired;
        }

        if (e.History.Count >= _options.MaxHistoryPerAlert)
        {
            return TransitionOutcome.HistoryFull;
        }

        e.History.Add(new AlertTransition(now, e.State, target, actor, note, target == AlertState.Dismissed ? reason : null));
        e.State = target;
        e.Reason = target == AlertState.Dismissed ? reason : null;
        return TransitionOutcome.Applied;
    }

    /// <summary>Expires stale open alerts and removes old closed ones. Cheap to call often; does work at most once a minute of event time.</summary>
    public void Sweep(DateTimeOffset watermark)
    {
        if (watermark - _lastSweep < TimeSpan.FromMinutes(1))
        {
            return;
        }

        _lastSweep = watermark;
        List<Entry>? remove = null;
        foreach (var e in _byId.Values)
        {
            var age = watermark - e.LastSeen;
            if (e.State is AlertState.Open or AlertState.Acknowledged)
            {
                if (age > _options.AlertLifetime && e.History.Count < _options.MaxHistoryPerAlert)
                {
                    e.History.Add(new AlertTransition(watermark, e.State, AlertState.Expired, "engine", "No recurrence within the alert lifetime.", null));
                    e.State = AlertState.Expired;
                    Expired++;
                }
            }
            else if (age > _options.TerminalRetention)
            {
                (remove ??= []).Add(e);
            }
        }

        if (remove is not null)
        {
            foreach (var e in remove)
            {
                Remove(e);
                Removed++;
            }
        }
    }

    private bool EvictOneClosed()
    {
        Entry? oldest = null;
        foreach (var e in _byId.Values)
        {
            if (e.State is AlertState.Open or AlertState.Acknowledged)
            {
                continue;
            }

            if (oldest is null || e.LastSeen < oldest.LastSeen)
            {
                oldest = e;
            }
        }

        if (oldest is null)
        {
            return false;
        }

        Remove(oldest);
        EvictedClosed++;
        return true;
    }

    private void Remove(Entry e)
    {
        _byId.Remove(e.AlertId);
        if (_latestByKey.TryGetValue(e.DedupKey, out var latest) && ReferenceEquals(latest, e))
        {
            _latestByKey.Remove(e.DedupKey);
        }
    }

    private void MergeProvenance(Entry e, List<Guid> ids, List<CollectorReference> collectors, bool synthetic, int workUnits, DateTimeOffset time)
    {
        foreach (var id in ids.Where(i => !e.EventIds.Contains(i)))
        {
            if (e.EventIds.Count >= _options.MaxProvenanceEvents)
            {
                e.EventIds.RemoveAt(1);
            }

            e.EventIds.Add(id);
        }

        foreach (var c in collectors.Where(c => !e.Collectors.Contains(c)).Take(Math.Max(0, 16 - e.Collectors.Count)))
        {
            e.Collectors.Add(c);
        }

        e.Synthetic |= synthetic;
        e.WorkUnits = workUnits;
        e.EvaluatedAt = time > e.EvaluatedAt ? time : e.EvaluatedAt;
    }

    private static Alert Snapshot(Entry e) => new()
    {
        AlertId = e.AlertId,
        Sequence = e.Sequence,
        DedupKey = e.DedupKey,
        State = e.State,
        DismissReason = e.Reason,
        Severity = e.Severity,
        Confidence = e.Confidence,
        Score = e.Score,
        Summary = e.Summary,
        Evidence = e.Evidence,
        DataQualityNotes = e.Notes,
        Subject = e.Subject,
        FirstSeenUtc = e.FirstSeen,
        LastSeenUtc = e.LastSeen,
        Occurrences = e.Occurrences,
        SuppressedOccurrences = e.Suppressed,
        History = [.. e.History],
        Provenance = new DetectionProvenance
        {
            EngineVersion = e.EngineVersion,
            EngineApiVersion = e.ApiVersion,
            RuleId = e.RuleId,
            RuleVersion = e.RuleVersion,
            RuleFingerprint = e.Fingerprint,
            RuleMaturity = e.Maturity,
            InputEventIds = [.. e.EventIds],
            Collectors = [.. e.Collectors],
            IncludesSyntheticTelemetry = e.Synthetic,
            WorkUnitsUsed = e.WorkUnits,
            EvaluatedAtUtc = e.EvaluatedAt,
        },
    };

    private sealed class Entry
    {
        public required string AlertId { get; init; }

        public required long Sequence { get; init; }

        public required string DedupKey { get; init; }

        public AlertState State { get; set; }

        public DismissReason? Reason { get; set; }

        public DetectionSeverity Severity { get; set; }

        public DetectionConfidence Confidence { get; set; }

        public int Score { get; set; }

        public required string Summary { get; set; }

        public required IReadOnlyList<EvidenceItem> Evidence { get; set; }

        public IReadOnlyList<string> Notes { get; set; } = [];

        public ProcessIdentity? Subject { get; set; }

        public DateTimeOffset FirstSeen { get; set; }

        public DateTimeOffset LastSeen { get; set; }

        public int Occurrences { get; set; }

        public int Suppressed { get; set; }

        public List<AlertTransition> History { get; } = [];

        public required string RuleId { get; init; }

        public required Version RuleVersion { get; init; }

        public required string Fingerprint { get; init; }

        public RuleMaturity Maturity { get; init; }

        public required string EngineVersion { get; init; }

        public int ApiVersion { get; init; }

        public required List<Guid> EventIds { get; init; }

        public required List<CollectorReference> Collectors { get; init; }

        public bool Synthetic { get; set; }

        public int WorkUnits { get; set; }

        public DateTimeOffset EvaluatedAt { get; set; }
    }
}
