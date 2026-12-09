using System;
using System.Collections.Generic;
using System.Linq;
using Matter.Contracts;
using Matter.ProcessIntelligence;

namespace Matter.Detection.Validation;

public sealed record CaseResult(string Name, CaseKind Kind, bool Passed, IReadOnlyList<string> Failures);

public sealed record FalsePositiveResult(string Scenario, int AlertsRaised, bool Declared, bool Passed, string? Detail);

/// <summary>
/// Measured on synthetic input on whatever machine ran the validation. Work units are deterministic. Elapsed times
/// are not and describe this run only; they are not a performance guarantee.
/// </summary>
public sealed record PerformanceMeasurement
{
    public long Evaluations { get; init; }

    public long TotalWorkUnits { get; init; }

    public int MaxWorkUnitsPerEvaluation { get; init; }

    public double MeanWorkUnitsPerEvaluation { get; init; }

    public double MeanMicrosecondsPerEvaluation { get; init; }

    public double MaxMicrosecondsPerEvaluation { get; init; }

    public int PeakStateEntries { get; init; }
}

public sealed record ValidationReport
{
    public required string RuleId { get; init; }

    public required Version RuleVersion { get; init; }

    public required IReadOnlyList<CaseResult> Cases { get; init; }

    public required IReadOnlyList<FalsePositiveResult> FalsePositives { get; init; }

    public required PerformanceMeasurement Performance { get; init; }

    public required IReadOnlyList<string> Failures { get; init; }

    public bool Passed => Failures.Count == 0;
}

/// <summary>Runs a rule's validation pack and the shared benign corpus on fresh engines and reports what happened.</summary>
public static class ValidationRunner
{
    public static ValidationReport Run(IDetectionRule rule, IEnumerable<BenignScenario>? corpus = null)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var m = rule.Manifest;
        var failures = new List<string>();
        var caseResults = new List<CaseResult>();
        var fpResults = new List<FalsePositiveResult>();
        var perf = new PerfAccumulator();

        var structure = ValidationPackStructure.Check(m, rule.Validation);
        failures.AddRange(structure.Select(s => "Pack: " + s));
        if (structure.Count > 0)
        {
            return Finish(rule, caseResults, fpResults, perf, failures);
        }

        foreach (var c in rule.Validation.Cases)
        {
            var run = Execute(rule, c.Events);
            perf.Add(run);
            var caseFailures = Compare(c, run);
            caseResults.Add(new CaseResult(c.Name, c.Kind, caseFailures.Count == 0, caseFailures));
            failures.AddRange(caseFailures.Select(f => $"Case '{c.Name}': {f}"));
        }

        var scenarios = (corpus ?? BenignCorpus.All).ToList();
        var declared = rule.Validation.KnownFalsePositives.ToDictionary(k => k.ScenarioName, StringComparer.Ordinal);
        foreach (var name in declared.Keys.Where(n => scenarios.All(s => s.Name != n)))
        {
            failures.Add($"Known false positive '{name}' does not name a corpus scenario.");
        }

        foreach (var s in scenarios)
        {
            var run = Execute(rule, s.Events);
            perf.Add(run);
            var count = run.Alerts.Count;
            var isDeclared = declared.ContainsKey(s.Name);
            var ok = isDeclared ? count > 0 : count == 0;
            string? detail = ok ? null : isDeclared ? "Declared as a known false positive but raised nothing; update the declaration." : $"Raised {count} alert(s) on benign behaviour without declaring it.";
            fpResults.Add(new FalsePositiveResult(s.Name, count, isDeclared, ok, detail));
            if (!ok)
            {
                failures.Add($"Benign scenario '{s.Name}': {detail}");
            }

            if (run.Faults > 0)
            {
                failures.Add($"Benign scenario '{s.Name}': the rule faulted or exceeded its budget.");
            }
        }

        return Finish(rule, caseResults, fpResults, perf, failures);
    }

    private static ValidationReport Finish(IDetectionRule rule, List<CaseResult> cases, List<FalsePositiveResult> fps, PerfAccumulator perf, List<string> failures) => new()
    {
        RuleId = rule.Manifest.Id,
        RuleVersion = rule.Manifest.Version,
        Cases = cases,
        FalsePositives = fps,
        Performance = perf.Build(),
        Failures = failures,
    };

    private static List<string> Compare(DetectionCase c, RunResult run)
    {
        var f = new List<string>();
        if (run.Faults > 0)
        {
            f.Add("The rule faulted or exceeded its budget.");
        }

        if (run.Alerts.Count != c.Expected.Count)
        {
            f.Add($"Expected {c.Expected.Count} alert(s), got {run.Alerts.Count}.");
            return f;
        }

        for (var i = 0; i < c.Expected.Count; i++)
        {
            var want = c.Expected[i];
            var got = run.Alerts[i];
            var codes = got.Evidence.Select(e => e.Code).ToHashSet(StringComparer.Ordinal);
            f.AddRange(want.EvidenceCodes.Where(x => !codes.Contains(x)).Select(x => $"Alert {i + 1} lacks evidence {x}."));
            f.AddRange(want.AbsentEvidenceCodes.Where(codes.Contains).Select(x => $"Alert {i + 1} has unexpected evidence {x}."));
            if (want.Severity is { } sev && got.Severity != sev)
            {
                f.Add($"Alert {i + 1} severity {got.Severity}, expected {sev}.");
            }

            if (want.Confidence is { } conf && got.Confidence != conf)
            {
                f.Add($"Alert {i + 1} confidence {got.Confidence}, expected {conf}.");
            }

            if (want.MinScore is { } min && got.Score < min)
            {
                f.Add($"Alert {i + 1} score {got.Score} below {min}.");
            }

            if (want.MaxScore is { } max && got.Score > max)
            {
                f.Add($"Alert {i + 1} score {got.Score} above {max}.");
            }

            if (want.Occurrences is { } occ && got.Occurrences != occ)
            {
                f.Add($"Alert {i + 1} has {got.Occurrences} occurrence(s), expected {occ}.");
            }
        }

        return f;
    }

    private static RunResult Execute(IDetectionRule rule, IReadOnlyList<ProcessedTelemetry> events)
    {
        var registry = new RuleRegistry(new RegistryOptions { ValidateOnRegister = false });
        var registered = registry.Register(rule);
        if (!registered.Accepted)
        {
            throw new InvalidOperationException("The rule could not be registered for validation: " + string.Join("; ", registered.Issues.Select(i => i.Detail)));
        }

        _ = registry.Enable(rule.Manifest.Id);
        var clock = new EventClock();
        var processes = new ProcessIntelligenceEngine(time: clock);
        var engine = new DetectionEngine(registry, new ProcessEngineContextSource(processes));
        var peak = 0;
        foreach (var item in events)
        {
            clock.Observe(item.Event.SourceTimeUtc);
            processes.Apply(item);
            engine.Evaluate(item);
            peak = Math.Max(peak, engine.GetRuleStatuses()[0].StateEntries);
        }

        var status = engine.GetRuleStatuses()[0];
        return new RunResult(engine.GetAlerts(), status, peak, status.Faults + status.BudgetExceeded + status.SlowEvaluations);
    }

    private sealed record RunResult(IReadOnlyList<Alert> Alerts, RuleStatus Status, int PeakState, long Faults);

    private sealed class PerfAccumulator
    {
        private long _evals;
        private long _units;
        private int _maxUnits;
        private TimeSpan _elapsed;
        private TimeSpan _maxElapsed;
        private int _peak;

        public void Add(RunResult r)
        {
            _evals += r.Status.Evaluations;
            _units += r.Status.WorkUnitsTotal;
            _maxUnits = Math.Max(_maxUnits, r.Status.MaxWorkUnitsObserved);
            _elapsed += r.Status.ElapsedTotal;
            if (r.Status.MaxElapsed > _maxElapsed)
            {
                _maxElapsed = r.Status.MaxElapsed;
            }

            _peak = Math.Max(_peak, r.PeakState);
        }

        public PerformanceMeasurement Build() => new()
        {
            Evaluations = _evals,
            TotalWorkUnits = _units,
            MaxWorkUnitsPerEvaluation = _maxUnits,
            MeanWorkUnitsPerEvaluation = _evals == 0 ? 0 : (double)_units / _evals,
            MeanMicrosecondsPerEvaluation = _evals == 0 ? 0 : _elapsed.TotalMicroseconds / _evals,
            MaxMicrosecondsPerEvaluation = _maxElapsed.TotalMicroseconds,
            PeakStateEntries = _peak,
        };
    }

    private sealed class EventClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Observe(DateTimeOffset t)
        {
            if (t > _now)
            {
                _now = t;
            }
        }
    }
}
