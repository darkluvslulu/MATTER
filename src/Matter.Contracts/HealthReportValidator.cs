using System;
using System.Collections.Generic;

namespace Matter.Contracts;

/// <summary>Validates health reports produced by components, which are not trusted to be well-formed.</summary>
public static class HealthReportValidator
{
    public const int MaxComponentLength = 64;
    public const int MaxReasonLength = 256;
    public const int MaxCounterCount = 16;

    public static ValidationResult Validate(HealthReport? report)
    {
        if (report is null)
        {
            return new ValidationResult(["report is null"]);
        }

        var errors = new List<string>();

        if (string.IsNullOrEmpty(report.Component) || report.Component.Length > MaxComponentLength
            || !ValidationRules.SimpleName().IsMatch(report.Component))
        {
            errors.Add("component must be a simple lowercase name of at most 64 characters");
        }

        if (!Enum.IsDefined(report.State))
        {
            errors.Add("state is not a defined value");
        }

        if (report.ObservedAtUtc.Offset != TimeSpan.Zero)
        {
            errors.Add("observed time must be expressed in UTC");
        }

        if (report.State is not HealthState.Healthy && string.IsNullOrWhiteSpace(report.Reason))
        {
            errors.Add("a reason is required for any state other than Healthy");
        }

        if (report.Reason is { } reason && (reason.Length > MaxReasonLength || ValidationRules.HasControlCharacters(reason)))
        {
            errors.Add("reason is too long or contains control characters");
        }

        ValidateCounters(report.Counters, errors);
        return new ValidationResult(errors);
    }

    private static void ValidateCounters(IReadOnlyDictionary<string, long>? counters, List<string> errors)
    {
        if (counters is null)
        {
            errors.Add("counters must not be null");
            return;
        }

        if (counters.Count > MaxCounterCount)
        {
            errors.Add($"too many counters (max {MaxCounterCount})");
            return;
        }

        foreach (var (key, value) in counters)
        {
            if (string.IsNullOrEmpty(key) || key.Length > SecurityEventValidator.MaxAttributeKeyLength
                || !ValidationRules.SimpleName().IsMatch(key))
            {
                errors.Add("counter name is invalid");
            }
            else if (value < 0)
            {
                errors.Add($"counter '{key}' must not be negative");
            }
        }
    }
}
