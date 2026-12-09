using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Matter.Contracts;

/// <summary>Outcome of validating an untrusted event. <see cref="Errors"/> is empty when valid.</summary>
public sealed record ValidationResult(IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>Strict, allocation-bounded validation for <see cref="SecurityEvent"/>. Fails closed: anything not explicitly allowed is rejected.</summary>
public static partial class SecurityEventValidator
{
    public const int MaxKindLength = 64;
    public const int MaxSubjectLength = 2048;
    public const int MaxAttributeCount = 32;
    public const int MaxAttributeKeyLength = 64;
    public const int MaxAttributeValueLength = 1024;

    [GeneratedRegex(@"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex KindPattern();

    [GeneratedRegex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex AttributeKeyPattern();

    public static ValidationResult Validate(SecurityEvent? evt)
    {
        if (evt is null)
        {
            return new ValidationResult(["event is null"]);
        }

        var errors = new List<string>();

        if (evt.SchemaVersion != SecurityEvent.CurrentSchemaVersion)
        {
            errors.Add($"unsupported schema version {evt.SchemaVersion}");
        }

        if (evt.EventId == Guid.Empty)
        {
            errors.Add("event id must not be empty");
        }

        if (evt.ObservedAtUtc.Offset != TimeSpan.Zero)
        {
            errors.Add("observed time must be expressed in UTC");
        }

        if (evt.Sequence < 0)
        {
            errors.Add("sequence must not be negative");
        }

        if (!Enum.IsDefined(evt.Source) || evt.Source == EventSource.Unknown)
        {
            errors.Add("source is not a defined, known value");
        }

        if (!Enum.IsDefined(evt.Severity))
        {
            errors.Add("severity is not a defined value");
        }

        if (!Enum.IsDefined(evt.Trust))
        {
            errors.Add("trust is not a defined value");
        }

        ValidateKind(evt.Kind, errors);
        ValidateText("subject", evt.Subject, MaxSubjectLength, allowNull: true, errors);
        ValidateAttributes(evt.Attributes, errors);

        return new ValidationResult(errors);
    }

    private static void ValidateKind(string? kind, List<string> errors)
    {
        if (string.IsNullOrEmpty(kind) || kind.Length > MaxKindLength || !KindPattern().IsMatch(kind))
        {
            errors.Add("kind must be dotted lowercase (e.g. process.start) and at most 64 characters");
        }
    }

    private static void ValidateAttributes(IReadOnlyDictionary<string, string>? attributes, List<string> errors)
    {
        if (attributes is null)
        {
            errors.Add("attributes must not be null");
            return;
        }

        if (attributes.Count > MaxAttributeCount)
        {
            errors.Add($"too many attributes (max {MaxAttributeCount})");
            return; // do not iterate attacker-sized collections
        }

        foreach (var (key, value) in attributes)
        {
            if (string.IsNullOrEmpty(key) || key.Length > MaxAttributeKeyLength || !AttributeKeyPattern().IsMatch(key))
            {
                errors.Add("attribute key is invalid");
                continue;
            }

            ValidateText($"attribute '{key}'", value, MaxAttributeValueLength, allowNull: false, errors);
        }
    }

    private static void ValidateText(string name, string? value, int maxLength, bool allowNull, List<string> errors)
    {
        if (value is null)
        {
            if (!allowNull)
            {
                errors.Add($"{name} must not be null");
            }

            return;
        }

        if (value.Length > maxLength)
        {
            errors.Add($"{name} exceeds {maxLength} characters");
            return;
        }

        foreach (var ch in value)
        {
            if (char.IsControl(ch))
            {
                errors.Add($"{name} contains control characters");
                return;
            }
        }
    }
}
