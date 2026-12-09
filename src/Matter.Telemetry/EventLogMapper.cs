using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Matter.Contracts;

namespace Matter.Telemetry;

public sealed record EventLogMapResult(TelemetryDraft? Draft, string? RejectReason, bool Recognised)
{
    public static EventLogMapResult NotRelevant { get; } = new(null, null, false);

    public static EventLogMapResult Reject(string reason) => new(null, reason, true);

    public static EventLogMapResult Ok(TelemetryDraft draft) => new(draft, null, true);
}

/// <summary>
/// Pure mapping from event log records to telemetry drafts. Fields are read by name; a recognised event with a
/// missing required field is rejected rather than guessed. Data minimisation: scheduled task definitions are
/// reduced to a hash and length, logons keep only SIDs (no account names, workstation names or addresses).
/// </summary>
public static class EventLogMapper
{
    public const string SecurityProvider = "Microsoft-Windows-Security-Auditing";
    public const string ServiceControlManagerProvider = "Service Control Manager";

    public static EventLogMapResult Map(EventLogRecordData record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return (record.Provider, record.EventId) switch
        {
            (ServiceControlManagerProvider, 7045) when IsChannel(record, "System") => MapService(record),
            (SecurityProvider, 4698) when IsChannel(record, "Security") => MapTask(record, ScheduledTaskChange.Created),
            (SecurityProvider, 4699) when IsChannel(record, "Security") => MapTask(record, ScheduledTaskChange.Deleted),
            (SecurityProvider, 4702) when IsChannel(record, "Security") => MapTask(record, ScheduledTaskChange.Updated),
            (SecurityProvider, 4624) when IsChannel(record, "Security") => MapLogon(record, LogonOutcome.Succeeded),
            (SecurityProvider, 4625) when IsChannel(record, "Security") => MapLogon(record, LogonOutcome.Failed),
            _ => EventLogMapResult.NotRelevant,
        };
    }

    private static bool IsChannel(EventLogRecordData r, string channel) => string.Equals(r.Channel, channel, StringComparison.OrdinalIgnoreCase);

    private static EventLogMapResult MapService(EventLogRecordData r)
    {
        if (!r.Data.TryGetValue("ServiceName", out var name) || string.IsNullOrWhiteSpace(name))
        {
            return EventLogMapResult.Reject("7045 without ServiceName");
        }

        return EventLogMapResult.Ok(Draft(r, new ServiceInstalledPayload
        {
            ServiceName = name,
            ImagePath = Get(r, "ImagePath"),
            ServiceType = Get(r, "ServiceType"),
            StartType = Get(r, "StartType"),
            AccountName = Get(r, "AccountName"),
        }));
    }

    private static EventLogMapResult MapTask(EventLogRecordData r, ScheduledTaskChange change)
    {
        if (!r.Data.TryGetValue("TaskName", out var name) || string.IsNullOrWhiteSpace(name))
        {
            return EventLogMapResult.Reject($"{r.EventId} without TaskName");
        }

        string? hash = null;
        int? length = null;
        if (r.Data.TryGetValue("TaskContent", out var content) && !string.IsNullOrEmpty(content))
        {
            // Task definitions can embed credentials or command lines; only a fingerprint is kept.
            hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
            length = content.Length;
        }

        return EventLogMapResult.Ok(Draft(r, new ScheduledTaskChangedPayload
        {
            Change = change,
            TaskName = name,
            DefinitionSha256 = hash,
            DefinitionLength = length,
            ActorSid = Get(r, "SubjectUserSid"),
        }));
    }

    private static EventLogMapResult MapLogon(EventLogRecordData r, LogonOutcome outcome)
    {
        if (!r.Data.TryGetValue("LogonType", out var typeText)
            || !int.TryParse(typeText, NumberStyles.None, CultureInfo.InvariantCulture, out var type))
        {
            return EventLogMapResult.Reject($"{r.EventId} without a numeric LogonType");
        }

        return EventLogMapResult.Ok(Draft(r, new LogonPayload
        {
            Outcome = outcome,
            LogonType = type,
            TargetSid = Get(r, "TargetUserSid"),
        }));
    }

    private static string? Get(EventLogRecordData r, string field)
        => r.Data.TryGetValue(field, out var v) && !string.IsNullOrEmpty(v) && v != "-" ? v : null;

    private static TelemetryDraft Draft(EventLogRecordData r, TelemetryPayload payload) => new()
    {
        DedupKey = $"eventlog:{r.Channel.ToUpperInvariant()}:{r.RecordId}",
        SourceTimeUtc = r.TimeCreatedUtc,
        TimeBasis = TimeBasis.Source,
        SourceRecordId = r.RecordId,
        Payload = payload,
    };
}
