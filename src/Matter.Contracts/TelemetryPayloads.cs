using System;

using System.Text.Json.Serialization;

namespace Matter.Contracts;

/// <summary>
/// Typed body of a telemetry event. The set of derived types is closed: polymorphic deserialisation accepts only
/// the discriminators listed here, so stored or received data cannot select an arbitrary type.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(ProcessStartedPayload), "process.started")]
[JsonDerivedType(typeof(ProcessExitedPayload), "process.exited")]
[JsonDerivedType(typeof(ProcessEnrichedPayload), "process.enriched")]
[JsonDerivedType(typeof(ServiceInstalledPayload), "service.installed")]
[JsonDerivedType(typeof(ScheduledTaskChangedPayload), "scheduled_task.changed")]
[JsonDerivedType(typeof(LogonPayload), "auth.logon")]
[JsonDerivedType(typeof(CollectionGapPayload), "telemetry.gap")]
public abstract record TelemetryPayload;

/// <summary>A process was observed starting. Command lines are deliberately not part of this payload.</summary>
public sealed record ProcessStartedPayload : TelemetryPayload
{
    public string? ImagePath { get; init; }

    public int? ParentProcessId { get; init; }

    /// <summary>Set only when the parent was observed and its start time precedes the child's (guards against id reuse).</summary>
    public ProcessIdentity? Parent { get; init; }

    /// <summary>
    /// True when the process was already running when collection began, so its start was not observed. Its start
    /// time is still a reported fact; whether it was seen being created is not.
    /// </summary>
    public bool IsBaseline { get; init; }
}

public sealed record ProcessExitedPayload : TelemetryPayload;

public sealed record ServiceInstalledPayload : TelemetryPayload
{
    public required string ServiceName { get; init; }

    public string? ImagePath { get; init; }

    public string? ServiceType { get; init; }

    public string? StartType { get; init; }

    /// <summary>Service account as reported by the operating system (for example LocalSystem). Collected only if configured.</summary>
    public string? AccountName { get; init; }
}

public enum ScheduledTaskChange
{
    Created = 0,
    Deleted = 1,
    Updated = 2,
}

/// <summary>A scheduled task changed. The task definition is not stored: only its hash and length.</summary>
public sealed record ScheduledTaskChangedPayload : TelemetryPayload
{
    public required ScheduledTaskChange Change { get; init; }

    public required string TaskName { get; init; }

    /// <summary>Upper-case hex SHA-256 of the task definition, when the source supplied one.</summary>
    public string? DefinitionSha256 { get; init; }

    public int? DefinitionLength { get; init; }

    /// <summary>Security identifier of the acting account. Account names are not collected.</summary>
    public string? ActorSid { get; init; }
}

public enum LogonOutcome
{
    Succeeded = 0,
    Failed = 1,
}

/// <summary>A logon attempt. Account names, workstation names and network addresses are not collected.</summary>
public sealed record LogonPayload : TelemetryPayload
{
    public required LogonOutcome Outcome { get; init; }

    public required int LogonType { get; init; }

    public string? TargetSid { get; init; }
}

public enum CollectionGapReason
{
    Unknown = 0,
    CollectorRestarted = 1,
    SequenceGap = 2,
    QueueOverflow = 3,
    SinkFailure = 4,
    SourceUnavailable = 5,
    SourceLogReset = 6,
    ReorderOverflow = 7,
    UnreadableRecord = 8,
}

/// <summary>Records that telemetry may be missing. A gap is data: downstream logic must never treat silence as safety.</summary>
public sealed record CollectionGapPayload : TelemetryPayload
{
    public required CollectionGapReason Reason { get; init; }

    public required string AffectedCollectorId { get; init; }

    public long? MissingCount { get; init; }

    public DateTimeOffset? GapStartUtc { get; init; }

    public DateTimeOffset? GapEndUtc { get; init; }
}
