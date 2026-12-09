using System;
using System.Collections.Generic;
using System.Linq;
using Matter.Contracts;

namespace Matter.Detection.Validation;

public enum CaseKind
{
    /// <summary>Behaviour the rule exists to describe. It must produce the expected alert and evidence.</summary>
    Positive = 0,

    /// <summary>Near-miss or benign behaviour. It must produce no alert.</summary>
    Negative = 1,

    /// <summary>A case added because something once went wrong. It names what.</summary>
    Regression = 2,
}

/// <summary>What one alert from a case must look like. Unset limits are not checked.</summary>
public sealed record ExpectedAlert
{
    /// <summary>Evidence codes that must all be present. Required: an alert whose reasons are not asserted is not tested.</summary>
    public required IReadOnlyList<string> EvidenceCodes { get; init; }

    public IReadOnlyList<string> AbsentEvidenceCodes { get; init; } = [];

    public DetectionSeverity? Severity { get; init; }

    public DetectionConfidence? Confidence { get; init; }

    public int? MinScore { get; init; }

    public int? MaxScore { get; init; }

    public int? Occurrences { get; init; }
}

public sealed record DetectionCase
{
    public required string Name { get; init; }

    public required CaseKind Kind { get; init; }

    public required string Description { get; init; }

    /// <summary>Synthetic events in the order they are delivered.</summary>
    public required IReadOnlyList<ProcessedTelemetry> Events { get; init; }

    /// <summary>Alerts the rule must raise, in order. Empty means the rule must raise none.</summary>
    public IReadOnlyList<ExpectedAlert> Expected { get; init; } = [];

    /// <summary>For regression cases: what went wrong and where it was found.</summary>
    public string? RegressionReference { get; init; }
}

/// <summary>A benign scenario on which a rule is known to raise an alert, and why that is accepted for now.</summary>
public sealed record KnownFalsePositive(string ScenarioName, string Reason);

/// <summary>Everything a rule must bring to be registered: cases, expectations and honest false-positive disclosures.</summary>
public sealed record RuleValidationPack
{
    public required IReadOnlyList<DetectionCase> Cases { get; init; }

    public IReadOnlyList<KnownFalsePositive> KnownFalsePositives { get; init; } = [];
}

public static class ValidationPackStructure
{
    /// <summary>Checks that a pack is complete. Says nothing about whether the cases pass; the runner does that.</summary>
    public static IReadOnlyList<string> Check(RuleManifest manifest, RuleValidationPack? pack)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var issues = new List<string>();
        if (pack is null || pack.Cases.Count == 0)
        {
            issues.Add("No validation cases.");
            return issues;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in pack.Cases)
        {
            if (string.IsNullOrWhiteSpace(c.Name) || !names.Add(c.Name))
            {
                issues.Add($"Case name '{c.Name}' is empty or duplicated.");
            }

            if (c.Events.Count == 0)
            {
                issues.Add($"Case '{c.Name}' has no events.");
            }

            if (c.Events.Any(e => e.Event.Provenance.Source != TelemetrySource.Synthetic))
            {
                issues.Add($"Case '{c.Name}' uses telemetry that is not marked synthetic.");
            }

            switch (c.Kind)
            {
                case CaseKind.Positive when c.Expected.Count == 0:
                    issues.Add($"Positive case '{c.Name}' expects no alert.");
                    break;
                case CaseKind.Negative when c.Expected.Count != 0:
                    issues.Add($"Negative case '{c.Name}' expects an alert.");
                    break;
                case CaseKind.Regression when string.IsNullOrWhiteSpace(c.RegressionReference):
                    issues.Add($"Regression case '{c.Name}' does not say what it guards against.");
                    break;
                default:
                    break;
            }

            if (c.Expected.Any(e => e.EvidenceCodes.Count == 0))
            {
                issues.Add($"Case '{c.Name}' expects an alert without expected evidence.");
            }
        }

        if (!pack.Cases.Any(c => c.Kind == CaseKind.Positive))
        {
            issues.Add("No positive case.");
        }

        if (!pack.Cases.Any(c => c.Kind == CaseKind.Negative))
        {
            issues.Add("No negative case.");
        }

        if (!pack.Cases.Any(c => c.Kind == CaseKind.Regression))
        {
            issues.Add("No regression case.");
        }

        if (manifest.KnownLimitations.Count == 0 || manifest.KnownLimitations.Any(string.IsNullOrWhiteSpace))
        {
            issues.Add("No known limitations declared.");
        }

        return issues;
    }
}
