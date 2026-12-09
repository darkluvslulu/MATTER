using System;
using System.Collections.Generic;

namespace Matter.Contracts;

/// <summary>Limits applied when validating telemetry. Defaults are the production configuration.</summary>
public sealed record TelemetryValidationOptions
{
    /// <summary>The synthetic source exists for tests. It is rejected unless a test configuration enables it.</summary>
    public bool AllowSyntheticSource { get; init; }

    /// <summary>How far in the future a timestamp may be before it is treated as a clock anomaly.</summary>
    public TimeSpan MaxFutureSkew { get; init; } = TimeSpan.FromMinutes(5);
}

/// <summary>
/// Strict validation of untrusted telemetry. Fails closed: anything not explicitly allowed is rejected, never
/// truncated or repaired. Telemetry is hostile input even when produced by a local collector.
/// </summary>
public static class TelemetryEventValidator
{
    public const int MaxDedupKeyLength = 256;
    public const int MaxCollectorIdLength = 64;
    public const int MaxVersionLength = 32;
    public const int MaxMechanismLength = 64;
    public const int MaxPathLength = 2048;
    public const int MaxNameLength = 256;
    public const int MaxSidLength = 184;
    public const int MaxLogonType = 100;
    public const int Sha256HexLength = 64;

    private static readonly DateTimeOffset EarliestPlausible = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static ValidationResult Validate(TelemetryEvent? evt, DateTimeOffset nowUtc, TelemetryValidationOptions? options = null)
    {
        if (evt is null)
        {
            return new ValidationResult(["event is null"]);
        }

        var opts = options ?? new TelemetryValidationOptions();
        var errors = new List<string>();

        if (evt.SchemaVersion != TelemetryEvent.CurrentSchemaVersion)
        {
            errors.Add($"unsupported schema version {evt.SchemaVersion}");
        }

        if (evt.EventId == Guid.Empty)
        {
            errors.Add("event id must not be empty");
        }

        CheckRequiredText("dedup key", evt.DedupKey, MaxDedupKeyLength, errors);
        ValidateProvenance(evt.Provenance, opts, errors);

        if (evt.CollectorEpoch == Guid.Empty)
        {
            errors.Add("collector epoch must not be empty");
        }

        if (evt.CollectorSequence < 1)
        {
            errors.Add("collector sequence must be at least 1");
        }

        CheckTime("source time", evt.SourceTimeUtc, nowUtc, opts, errors);
        CheckTime("collected time", evt.CollectedAtUtc, nowUtc, opts, errors);

        if (evt.Subject is not null)
        {
            ValidateIdentity("subject", evt.Subject, nowUtc, opts, errors);
        }

        if (evt.Payload is null)
        {
            errors.Add("payload is missing");
        }
        else
        {
            ValidatePayload(evt.Payload, nowUtc, opts, errors);
        }

        return new ValidationResult(errors);
    }

    private static void ValidateProvenance(TelemetryProvenance? p, TelemetryValidationOptions opts, List<string> errors)
    {
        if (p is null)
        {
            errors.Add("provenance is missing");
            return;
        }

        CheckRequiredText("collector id", p.CollectorId, MaxCollectorIdLength, errors);
        CheckRequiredText("collector version", p.CollectorVersion, MaxVersionLength, errors);
        CheckRequiredText("mechanism", p.Mechanism, MaxMechanismLength, errors);

        if (!Enum.IsDefined(p.Source) || p.Source == TelemetrySource.Unknown)
        {
            errors.Add("source is unknown or undefined");
        }
        else if (p.Source == TelemetrySource.Synthetic && !opts.AllowSyntheticSource)
        {
            errors.Add("synthetic source is not allowed in this configuration");
        }

        if (!Enum.IsDefined(p.TimeBasis) || p.TimeBasis == TimeBasis.Unknown)
        {
            errors.Add("time basis is unknown or undefined");
        }

        if (p.SourceRecordId is < 0)
        {
            errors.Add("source record id must not be negative");
        }
    }

    private static void ValidatePayload(TelemetryPayload payload, DateTimeOffset now, TelemetryValidationOptions opts, List<string> errors)
    {
        switch (payload)
        {
            case ProcessStartedPayload p:
                CheckOptionalText("image path", p.ImagePath, MaxPathLength, errors);
                if (p.ParentProcessId is < 0)
                {
                    errors.Add("parent process id must not be negative");
                }

                if (p.Parent is not null)
                {
                    ValidateIdentity("parent", p.Parent, now, opts, errors);
                }

                break;
            case ProcessExitedPayload:
                break;
            case ProcessEnrichedPayload e:
                ValidateEnriched(e, errors);
                break;
            case ServiceInstalledPayload s:
                CheckRequiredText("service name", s.ServiceName, MaxNameLength, errors);
                CheckOptionalText("service image path", s.ImagePath, MaxPathLength, errors);
                CheckOptionalText("service type", s.ServiceType, MaxNameLength, errors);
                CheckOptionalText("start type", s.StartType, MaxNameLength, errors);
                CheckOptionalText("service account", s.AccountName, MaxNameLength, errors);
                break;
            case ScheduledTaskChangedPayload t:
                if (!Enum.IsDefined(t.Change))
                {
                    errors.Add("task change is not a defined value");
                }

                CheckRequiredText("task name", t.TaskName, MaxPathLength, errors);
                CheckOptionalText("actor sid", t.ActorSid, MaxSidLength, errors);
                if (t.DefinitionSha256 is not null && !IsUpperHex(t.DefinitionSha256, Sha256HexLength))
                {
                    errors.Add("definition hash must be 64 upper-case hex characters");
                }

                if (t.DefinitionLength is < 0)
                {
                    errors.Add("definition length must not be negative");
                }

                break;
            case LogonPayload l:
                if (!Enum.IsDefined(l.Outcome))
                {
                    errors.Add("logon outcome is not a defined value");
                }

                if (l.LogonType is < 0 or > MaxLogonType)
                {
                    errors.Add("logon type is out of range");
                }

                CheckOptionalText("target sid", l.TargetSid, MaxSidLength, errors);
                break;
            case CollectionGapPayload g:
                if (!Enum.IsDefined(g.Reason))
                {
                    errors.Add("gap reason is not a defined value");
                }

                CheckRequiredText("affected collector id", g.AffectedCollectorId, MaxCollectorIdLength, errors);
                if (g.MissingCount is < 0)
                {
                    errors.Add("missing count must not be negative");
                }

                if (g.GapStartUtc is { } gs && g.GapEndUtc is { } ge && ge < gs)
                {
                    errors.Add("gap end precedes gap start");
                }

                break;
            default:
                errors.Add("payload type is not recognised");
                break;
        }
    }

    public const int MaxPublisherLength = 512;

    private static void ValidateEnriched(ProcessEnrichedPayload e, List<string> errors)
    {
        if (e.Hash is null || e.Signature is null || e.Security is null || e.CommandLine is null)
        {
            errors.Add("enrichment groups must all be present");
            return;
        }

        CheckState("image path state", e.ImagePathState, errors);
        CheckOptionalText("image path", e.ImagePath, MaxPathLength, errors);
        if ((e.ImagePathState == MetadataState.Available) != (e.ImagePath is not null))
        {
            errors.Add("image path must be present exactly when its state is Available");
        }

        CheckState("hash state", e.Hash.State, errors);
        if (e.Hash.Sha256 is not null && !IsUpperHex(e.Hash.Sha256, Sha256HexLength))
        {
            errors.Add("file hash must be 64 upper-case hex characters");
        }

        if (e.Hash.FileLength is < 0)
        {
            errors.Add("file length must not be negative");
        }

        if (e.Hash.State != MetadataState.Available && (e.Hash.Sha256 is not null || e.Hash.FileLength is not null))
        {
            errors.Add("file hash data requires state Available");
        }

        if (e.Hash.State == MetadataState.Available && e.Hash.Sha256 is null)
        {
            errors.Add("file hash is missing although state is Available");
        }

        CheckState("signature state", e.Signature.State, errors);
        if (!Enum.IsDefined(e.Signature.Kind))
        {
            errors.Add("signature kind is not a defined value");
        }

        CheckOptionalText("publisher", e.Signature.PublisherSubject, MaxPublisherLength, errors);
        if (e.Signature.CertificateThumbprint is { } tp && !(IsUpperHex(tp, 40) || IsUpperHex(tp, Sha256HexLength)))
        {
            errors.Add("certificate thumbprint must be 40 or 64 upper-case hex characters");
        }

        if (e.Signature.State != MetadataState.Available
            && (e.Signature.PublisherSubject is not null || e.Signature.CertificateThumbprint is not null || e.Signature.Kind != SignatureKind.NotChecked))
        {
            errors.Add("signature data requires state Available");
        }

        CheckState("security state", e.Security.State, errors);
        if (!Enum.IsDefined(e.Security.Integrity))
        {
            errors.Add("integrity level is not a defined value");
        }

        if (e.Security.UserSid is { } sid && !IsSid(sid))
        {
            errors.Add("user sid is not a well-formed security identifier");
        }

        if (e.Security.SessionId is < 0)
        {
            errors.Add("session id must not be negative");
        }

        if (e.Security.State != MetadataState.Available
            && (e.Security.UserSid is not null || e.Security.IsElevated is not null || e.Security.SessionId is not null || e.Security.Integrity != IntegrityLevel.Unknown))
        {
            errors.Add("security data requires state Available");
        }

        CheckState("command line state", e.CommandLine.State, errors);
        if (!Enum.IsDefined(e.CommandLine.Policy))
        {
            errors.Add("command line policy is not a defined value");
        }

        if (e.CommandLine.Sha256 is not null && !IsUpperHex(e.CommandLine.Sha256, Sha256HexLength))
        {
            errors.Add("command line hash must be 64 upper-case hex characters");
        }

        if (e.CommandLine.Length is < 0)
        {
            errors.Add("command line length must not be negative");
        }

        if (e.CommandLine.State != MetadataState.Available
            && (e.CommandLine.Sha256 is not null || e.CommandLine.Length is not null))
        {
            errors.Add("command line data requires state Available");
        }

        if (e.CommandLine.Policy == CommandLinePolicy.None
            && (e.CommandLine.State == MetadataState.Available || e.CommandLine.Sha256 is not null || e.CommandLine.Length is not null))
        {
            errors.Add("command line data present although policy is None");
        }
    }

    private static void CheckState(string name, MetadataState state, List<string> errors)
    {
        if (!Enum.IsDefined(state))
        {
            errors.Add($"{name} is not a defined value");
        }
    }

    private static bool IsSid(string value)
    {
        // S-1-<authority>-<subauthority>(-<subauthority>)*, decimal only, bounded length and count.
        if (value.Length is < 8 or > MaxSidLength || !value.StartsWith("S-1-", StringComparison.Ordinal))
        {
            return false;
        }

        var parts = value.Split('-');
        if (parts.Length is < 4 or > 17)
        {
            return false;
        }

        for (var i = 2; i < parts.Length; i++)
        {
            if (parts[i].Length is 0 or > 20)
            {
                return false;
            }

            foreach (var ch in parts[i])
            {
                if (ch is < '0' or > '9')
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void ValidateIdentity(string name, ProcessIdentity id, DateTimeOffset now, TelemetryValidationOptions opts, List<string> errors)
    {
        if (id.ProcessId < 0)
        {
            errors.Add($"{name} process id must not be negative");
        }

        CheckTime($"{name} start time", id.StartTimeUtc, now, opts, errors);
    }

    private static void CheckTime(string name, DateTimeOffset value, DateTimeOffset now, TelemetryValidationOptions opts, List<string> errors)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            errors.Add($"{name} must be expressed in UTC");
        }
        else if (value < EarliestPlausible)
        {
            errors.Add($"{name} is before 2000-01-01");
        }
        else if (value > now + opts.MaxFutureSkew)
        {
            errors.Add($"{name} is in the future beyond the allowed clock skew");
        }
    }

    private static void CheckRequiredText(string name, string? value, int max, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max || ValidationRules.HasControlCharacters(value))
        {
            errors.Add($"{name} is missing, too long or contains control characters");
        }
    }

    private static void CheckOptionalText(string name, string? value, int max, List<string> errors)
    {
        if (value is not null && (value.Length > max || ValidationRules.HasControlCharacters(value)))
        {
            errors.Add($"{name} is too long or contains control characters");
        }
    }

    private static bool IsUpperHex(string value, int length)
    {
        if (value.Length != length)
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (ch is not ((>= '0' and <= '9') or (>= 'A' and <= 'F')))
            {
                return false;
            }
        }

        return true;
    }
}
