using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Core;
using Matter.Telemetry;

namespace Matter.Detection;

public sealed record RuleStatus
{
    public required string RuleId { get; init; }

    public required Version Version { get; init; }

    public required RuleMaturity Maturity { get; init; }

    public bool Enabled { get; init; }

    public bool Faulted { get; init; }

    public long Evaluations { get; init; }

    public long FindingsEmitted { get; init; }

    public long FindingsAccepted { get; init; }

    public long BudgetExceeded { get; init; }

    public long Faults { get; init; }

    public long SlowEvaluations { get; init; }

    public long WorkUnitsTotal { get; init; }

    public int MaxWorkUnitsObserved { get; init; }

    public TimeSpan ElapsedTotal { get; init; }

    public TimeSpan MaxElapsed { get; init; }

    public int StateEntries { get; init; }

    /// <summary>The exception type name of the last fault. Never the message, which could carry telemetry content.</summary>
    public string? LastFault { get; init; }
}

public sealed record DetectionDiagnostics
{
    public long EventsReceived { get; init; }

    public long DuplicateEvents { get; init; }

    public long NotApplicable { get; init; }

    public long InputsUnavailable { get; init; }

    public long RuleEvaluations { get; init; }

    public long RulesSkippedForEventBudget { get; init; }

    public long FindingsEmitted { get; init; }

    public long FindingsAccepted { get; init; }

    public long FindingsOverPerRuleLimit { get; init; }

    public long SeverityClamped { get; init; }

    public long ConfidenceClamped { get; init; }

    public long TextTruncated { get; init; }

    public IReadOnlyDictionary<string, long> FindingsRejected { get; init; } = new Dictionary<string, long>();

    public long AlertsCreated { get; init; }

    public long AlertsMerged { get; init; }

    public long AlertsSuppressed { get; init; }

    public long AlertsDropped { get; init; }

    public long AlertsExpired { get; init; }

    public long ClosedAlertsEvicted { get; init; }

    public long ClosedAlertsRemoved { get; init; }

    public long RulesQuarantined { get; init; }

    public int AlertsHeld { get; init; }

    public int AlertsOpen { get; init; }

    public long WorkUnitsTotal { get; init; }
}

public sealed record EvaluationSummary
{
    public bool Duplicate { get; init; }

    public bool Applicable { get; init; }

    public int RulesEvaluated { get; init; }

    public int AlertsCreated { get; init; }

    public int AlertsMerged { get; init; }

    public int AlertsSuppressed { get; init; }

    public int AlertsDropped { get; init; }
}

/// <summary>
/// Evaluates telemetry against enabled rules and manages the resulting alerts. Deterministic given the same events,
/// rules and options. Offline: it opens no network connection and reads no file. It has no ability to act on
/// processes, files or the system, and it never will without a separate, reviewed, operator-approved response design.
/// </summary>
public sealed class DetectionEngine
{
    public const int ApiVersion = 1;

    public const string EngineVersion = "0.1.0-experimental";

    private readonly RuleRegistry _registry;
    private readonly IProcessContextSource _processes;
    private readonly DetectionOptions _options;
    private readonly TimeProvider _time;
    private readonly AlertManager _alerts;
    private readonly HashSet<Guid> _seen = [];
    private readonly Queue<Guid> _seenOrder = new();
    private readonly SortedDictionary<string, long> _rejected = new(StringComparer.Ordinal);
    private DateTimeOffset _watermark = DateTimeOffset.MinValue;

    private long _events;
    private long _duplicates;
    private long _notApplicable;
    private long _unavailable;
    private long _evaluations;
    private long _skipped;
    private long _emitted;
    private long _accepted;
    private long _overLimit;
    private long _severityClamped;
    private long _confidenceClamped;
    private long _truncated;
    private long _quarantined;
    private long _workUnits;

    public DetectionEngine(RuleRegistry registry, IProcessContextSource processes, DetectionOptions? options = null, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(processes);
        _options = options ?? new DetectionOptions();
        _options.Validate();
        _registry = registry;
        _processes = processes;
        _time = time ?? TimeProvider.System;
        _alerts = new AlertManager(_options);
    }

    public RuleRegistry Rules => _registry;

    /// <summary>
    /// Evaluates one event. The process intelligence engine must already have applied it. Never throws for rule or
    /// input problems: those are counted and reported through diagnostics.
    /// </summary>
    public EvaluationSummary Evaluate(ProcessedTelemetry item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_registry.Gate)
        {
            _events++;
            var ev = item.Event;
            if (!_seen.Add(ev.EventId))
            {
                _duplicates++;
                return new EvaluationSummary { Duplicate = true };
            }

            _seenOrder.Enqueue(ev.EventId);
            while (_seenOrder.Count > _options.MaxRememberedEvents)
            {
                _seen.Remove(_seenOrder.Dequeue());
            }

            if (ev.SourceTimeUtc > _watermark)
            {
                _watermark = ev.SourceTimeUtc;
            }

            _alerts.Sweep(_watermark);

            var input = BuildInput(ev);
            if (input is null)
            {
                return new EvaluationSummary { Applicable = false };
            }

            return Dispatch(input);
        }
    }

    public Alert? GetAlert(string alertId)
    {
        ArgumentException.ThrowIfNullOrEmpty(alertId);
        lock (_registry.Gate)
        {
            return _alerts.Get(alertId);
        }
    }

    public IReadOnlyList<Alert> GetAlerts(AlertState? state = null, string? ruleId = null)
    {
        lock (_registry.Gate)
        {
            return _alerts.List(state, ruleId);
        }
    }

    /// <summary>Moves an alert through its lifecycle. Records who did it. Changes nothing outside the alert.</summary>
    public TransitionOutcome Transition(string alertId, AlertState target, string actor, string? note = null, DismissReason? reason = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(alertId);
        lock (_registry.Gate)
        {
            return _alerts.Transition(alertId, target, actor, note, reason, _time.GetUtcNow());
        }
    }

    public IReadOnlyList<RuleStatus> GetRuleStatuses()
    {
        lock (_registry.Gate)
        {
            return [.. _registry.AllSlots().Select(s => new RuleStatus
            {
                RuleId = s.Rule.Manifest.Id,
                Version = s.Rule.Manifest.Version,
                Maturity = s.Rule.Manifest.Maturity,
                Enabled = s.Enabled,
                Faulted = s.Faulted,
                Evaluations = s.Evaluations,
                FindingsEmitted = s.FindingsEmitted,
                FindingsAccepted = s.FindingsAccepted,
                BudgetExceeded = s.BudgetExceeded,
                Faults = s.Faults,
                SlowEvaluations = s.SlowEvaluations,
                WorkUnitsTotal = s.WorkUnitsTotal,
                MaxWorkUnitsObserved = s.MaxWorkUnits,
                ElapsedTotal = s.ElapsedTotal,
                MaxElapsed = s.MaxElapsed,
                StateEntries = s.State.CurrentEntries,
                LastFault = s.LastFault,
            })];
        }
    }

    public DetectionDiagnostics GetDiagnostics()
    {
        lock (_registry.Gate)
        {
            return new DetectionDiagnostics
            {
                EventsReceived = _events,
                DuplicateEvents = _duplicates,
                NotApplicable = _notApplicable,
                InputsUnavailable = _unavailable,
                RuleEvaluations = _evaluations,
                RulesSkippedForEventBudget = _skipped,
                FindingsEmitted = _emitted,
                FindingsAccepted = _accepted,
                FindingsOverPerRuleLimit = _overLimit,
                SeverityClamped = _severityClamped,
                ConfidenceClamped = _confidenceClamped,
                TextTruncated = _truncated,
                FindingsRejected = new Dictionary<string, long>(_rejected),
                AlertsCreated = _alerts.Created,
                AlertsMerged = _alerts.Merged,
                AlertsSuppressed = _alerts.Suppressed,
                AlertsDropped = _alerts.Dropped,
                AlertsExpired = _alerts.Expired,
                ClosedAlertsEvicted = _alerts.EvictedClosed,
                ClosedAlertsRemoved = _alerts.Removed,
                RulesQuarantined = _quarantined,
                AlertsHeld = _alerts.Count,
                AlertsOpen = _alerts.CountIn(AlertState.Open),
                WorkUnitsTotal = _workUnits,
            };
        }
    }

    private DetectionInput? BuildInput(TelemetryEvent ev)
    {
        switch (ev.Payload)
        {
            case ProcessStartedPayload p when ev.Subject is { } subject:
                {
                    var view = _processes.GetProcess(subject);
                    if (view is null)
                    {
                        _unavailable++;
                        return null;
                    }

                    return new ProcessStartInput { Event = ev, Process = view, Relationship = _processes.Describe(subject), IsBaseline = p.IsBaseline };
                }

            case ProcessExitedPayload when ev.Subject is { } subject:
                return new ProcessExitInput { Event = ev, Identity = subject, Process = _processes.GetProcess(subject) };

            case ProcessEnrichedPayload e when ev.Subject is { } subject:
                {
                    var view = _processes.GetProcess(subject);
                    if (view is null)
                    {
                        _unavailable++;
                        return null;
                    }

                    return new ProcessEnrichedInput { Event = ev, Process = view, Relationship = _processes.Describe(subject), Metadata = e };
                }

            case ProcessStartedPayload or ProcessExitedPayload or ProcessEnrichedPayload:
                _unavailable++;
                return null;
            case ServiceInstalledPayload s:
                return new ServiceInstalledInput { Event = ev, Service = s };
            case ScheduledTaskChangedPayload t:
                return new ScheduledTaskInput { Event = ev, Task = t };
            case LogonPayload l:
                return new LogonInput { Event = ev, Logon = l };
            default:
                _notApplicable++;
                return null;
        }
    }

    private EvaluationSummary Dispatch(DetectionInput input)
    {
        var bit = 1u << (int)input.Kind;
        var eventBudget = _options.MaxWorkUnitsPerEvent;
        int created = 0, merged = 0, suppressed = 0, dropped = 0, ran = 0;

        foreach (var slot in _registry.ActiveSlots)
        {
            if ((slot.InputMask & bit) == 0)
            {
                continue;
            }

            if (eventBudget <= 0)
            {
                _skipped++;
                continue;
            }

            var ruleBudget = slot.Rule.Manifest.Budget;
            var effective = Math.Min(ruleBudget.MaxWorkUnitsPerEvaluation, eventBudget);
            var limitedByEvent = effective < ruleBudget.MaxWorkUnitsPerEvaluation;
            var context = new RuleContext(input, slot.State, _processes, effective, _options.MaxFindingsPerRuleEvaluation);

            slot.Evaluations++;
            _evaluations++;
            ran++;
            var start = _time.GetTimestamp();
            var faulted = false;
            var keepFindings = true;
            try
            {
                slot.Rule.Evaluate(context, input);
            }
            catch (DetectionBudgetExceededException)
            {
                keepFindings = false;
                if (!limitedByEvent)
                {
                    slot.BudgetExceeded++;
                    faulted = true;
                    slot.LastFault = nameof(DetectionBudgetExceededException);
                }
                else
                {
                    _skipped++;
                }
            }
#pragma warning disable CA1031 // A faulty rule must not stop other rules or the telemetry path; the fault is counted by type, reported, and repeated faults quarantine the rule.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                keepFindings = false;
                faulted = true;
                slot.Faults++;
                slot.LastFault = ex.GetType().Name;
            }

            var elapsed = _time.GetElapsedTime(start);
            var used = context.WorkUnitsUsed;
            slot.WorkUnitsTotal += used;
            _workUnits += used;
            eventBudget -= used;
            slot.MaxWorkUnits = Math.Max(slot.MaxWorkUnits, used);
            slot.ElapsedTotal += elapsed;
            if (elapsed > slot.MaxElapsed)
            {
                slot.MaxElapsed = elapsed;
            }

            if (elapsed > ruleBudget.MaxElapsedPerEvaluation)
            {
                slot.SlowEvaluations++;
                faulted = true;
                slot.LastFault ??= "SlowEvaluation";
            }

            _overLimit += context.FindingsOverLimit;
            if (keepFindings)
            {
                foreach (var finding in context.Findings)
                {
                    slot.FindingsEmitted++;
                    _emitted++;
                    var outcome = Accept(slot, finding, input, used);
                    switch (outcome)
                    {
                        case RaiseOutcome.Created:
                            created++;
                            break;
                        case RaiseOutcome.Merged:
                            merged++;
                            break;
                        case RaiseOutcome.Suppressed:
                            suppressed++;
                            break;
                        case RaiseOutcome.Dropped:
                            dropped++;
                            break;
                        default:
                            break;
                    }
                }
            }

            if (faulted)
            {
                slot.ConsecutiveFaults++;
                if (slot.ConsecutiveFaults >= _options.MaxConsecutiveFaults)
                {
                    _registry.Quarantine(slot);
                    _quarantined++;
                }
            }
            else
            {
                slot.ConsecutiveFaults = 0;
            }
        }

        return new EvaluationSummary
        {
            Applicable = true,
            RulesEvaluated = ran,
            AlertsCreated = created,
            AlertsMerged = merged,
            AlertsSuppressed = suppressed,
            AlertsDropped = dropped,
        };
    }

    private RaiseOutcome? Accept(RuleSlot slot, Finding finding, DetectionInput input, int workUnits)
    {
        var m = slot.Rule.Manifest;
        var reason = Validate(finding, out var score);
        if (reason is null && score < _options.MinScoreToAlert)
        {
            reason = "ScoreBelowThreshold";
        }

        if (reason is not null)
        {
            _rejected[reason] = _rejected.GetValueOrDefault(reason) + 1;
            return null;
        }

        var severity = finding.Severity;
        if (severity > m.MaxSeverity)
        {
            severity = m.MaxSeverity;
            _severityClamped++;
        }

        var cap = m.Maturity == RuleMaturity.Experimental ? (DetectionConfidence)Math.Min((int)m.MaxConfidence, (int)DetectionConfidence.Medium) : m.MaxConfidence;
        var confidence = finding.Confidence;
        if (confidence > cap)
        {
            confidence = cap;
            _confidenceClamped++;
        }

        var bounded = finding with
        {
            Severity = severity,
            Confidence = confidence,
            Summary = Trim(finding.Summary),
            Evidence = [.. finding.Evidence.Select(e => e with
            {
                Description = Trim(e.Description),
                Facts = [.. e.Facts.Select(f => new EvidenceFact(Trim(f.Name), Trim(f.Value)))],
            })],
            DataQualityNotes = [.. finding.DataQualityNotes.Take(8).Select(Trim)],
        };

        slot.FindingsAccepted++;
        _accepted++;
        var events = new List<TelemetryEvent>(1 + finding.RelatedEvents.Count) { input.Event };
        events.AddRange(finding.RelatedEvents.Take(_options.MaxProvenanceEvents));
        var (outcome, _) = _alerts.Raise(m.Id, m.Version, slot.Fingerprint, m.Maturity, bounded, score, events, workUnits, input.Time, EngineVersion, ApiVersion);
        return outcome;
    }

    private string? Validate(Finding f, out int score)
    {
        score = 0;
        if (string.IsNullOrWhiteSpace(f.DedupKey) || f.DedupKey.Length > 256 || string.IsNullOrWhiteSpace(f.Summary))
        {
            return "InvalidFinding";
        }

        if (!Enum.IsDefined(f.Severity) || !Enum.IsDefined(f.Confidence))
        {
            return "InvalidFinding";
        }

        if (f.Evidence is null || f.Evidence.Count == 0)
        {
            return "NoEvidence";
        }

        if (f.Evidence.Count > _options.MaxEvidencePerFinding)
        {
            return "TooMuchEvidence";
        }

        var sum = 0;
        foreach (var e in f.Evidence)
        {
            if (string.IsNullOrWhiteSpace(e.Code) || e.Code.Length > 64 || string.IsNullOrWhiteSpace(e.Description)
                || Math.Abs(e.Points) > _options.MaxPointsPerEvidence || e.Facts.Count > _options.MaxFactsPerEvidence)
            {
                return "InvalidEvidence";
            }

            sum += e.Points;
        }

        score = Math.Clamp(sum, 0, 100);
        return null;
    }

    private string Trim(string text)
    {
        if (text.Length <= _options.MaxTextLength)
        {
            return text;
        }

        _truncated++;
        return string.Concat(text.AsSpan(0, _options.MaxTextLength - 1), "…");
    }
}

/// <summary>
/// Pipeline sink that evaluates telemetry after the wrapped sink has accepted it. Wrap the process intelligence sink
/// so process state is current. Evaluation never fails the pipeline, and redelivered events are ignored.
/// </summary>
public sealed class DetectionSink : ITelemetrySink
{
    private readonly ITelemetrySink _inner;
    private readonly DetectionEngine _engine;

    public DetectionSink(ITelemetrySink inner, DetectionEngine engine)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(engine);
        _inner = inner;
        _engine = engine;
    }

    public async ValueTask<Result> WriteBatchAsync(IReadOnlyList<ProcessedTelemetry> batch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var result = await _inner.WriteBatchAsync(batch, cancellationToken).ConfigureAwait(false);
        if (result.IsSuccess)
        {
            foreach (var item in batch)
            {
                _engine.Evaluate(item);
            }
        }

        return result;
    }
}
