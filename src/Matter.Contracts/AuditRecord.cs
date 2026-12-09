using System;

namespace Matter.Contracts;

public enum AuditOutcome
{
    Succeeded = 0,
    Denied = 1,
    Failed = 2,
}

/// <summary>
/// Record of a privileged or security-relevant decision. Denied attempts are audited as well as successes.
/// A destructive action must have its record persisted <em>before</em> execution (outcome recorded afterwards by a second record).
/// </summary>
public sealed record AuditRecord
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public required Guid AuditId { get; init; }

    public required DateTimeOffset OccurredAtUtc { get; init; }

    /// <summary>Monotonic per-store sequence number; gaps indicate deletion.</summary>
    public required long Sequence { get; init; }

    /// <summary>Authenticated principal identifier (for example a Windows SID), supplied by the service, never by the caller.</summary>
    public required string Actor { get; init; }

    /// <summary>Registered command or action identifier, dotted lowercase (for example <c>response.quarantine_file</c>).</summary>
    public required string Action { get; init; }

    public string? Target { get; init; }

    public required AuditOutcome Outcome { get; init; }

    public string? Reason { get; init; }

    /// <summary>Links records belonging to one request or plan.</summary>
    public Guid? CorrelationId { get; init; }
}
