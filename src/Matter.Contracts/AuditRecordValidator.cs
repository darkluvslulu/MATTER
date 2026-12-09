using System;
using System.Collections.Generic;

namespace Matter.Contracts;

public static class AuditRecordValidator
{
    public const int MaxActorLength = 184; // longest textual SID
    public const int MaxActionLength = 64;
    public const int MaxTargetLength = 2048;
    public const int MaxReasonLength = 256;

    public static ValidationResult Validate(AuditRecord? record)
    {
        if (record is null)
        {
            return new ValidationResult(["record is null"]);
        }

        var errors = new List<string>();

        if (record.SchemaVersion != AuditRecord.CurrentSchemaVersion)
        {
            errors.Add($"unsupported schema version {record.SchemaVersion}");
        }

        if (record.AuditId == Guid.Empty)
        {
            errors.Add("audit id must not be empty");
        }

        if (record.OccurredAtUtc.Offset != TimeSpan.Zero)
        {
            errors.Add("occurrence time must be expressed in UTC");
        }

        if (record.Sequence < 0)
        {
            errors.Add("sequence must not be negative");
        }

        if (string.IsNullOrWhiteSpace(record.Actor) || record.Actor.Length > MaxActorLength || ValidationRules.HasControlCharacters(record.Actor))
        {
            errors.Add("actor is missing, too long or contains control characters");
        }

        if (string.IsNullOrEmpty(record.Action) || record.Action.Length > MaxActionLength || !ValidationRules.DottedName().IsMatch(record.Action))
        {
            errors.Add("action must be dotted lowercase (e.g. response.quarantine_file) and at most 64 characters");
        }

        if (!Enum.IsDefined(record.Outcome))
        {
            errors.Add("outcome is not a defined value");
        }

        CheckOptionalText("target", record.Target, MaxTargetLength, errors);
        CheckOptionalText("reason", record.Reason, MaxReasonLength, errors);

        if (record.Outcome is AuditOutcome.Denied or AuditOutcome.Failed && string.IsNullOrWhiteSpace(record.Reason))
        {
            errors.Add("a reason is required for denied or failed outcomes");
        }

        if (record.CorrelationId == Guid.Empty)
        {
            errors.Add("correlation id, when present, must not be empty");
        }

        return new ValidationResult(errors);
    }

    private static void CheckOptionalText(string name, string? value, int max, List<string> errors)
    {
        if (value is not null && (value.Length > max || ValidationRules.HasControlCharacters(value)))
        {
            errors.Add($"{name} is too long or contains control characters");
        }
    }
}
