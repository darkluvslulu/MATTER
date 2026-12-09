using System;
using System.Collections.Generic;

namespace Matter.Contracts;

/// <summary>Component that produced an event. Producers are never trusted by identity alone; see <see cref="EventTrust"/>.</summary>
public enum EventSource
{
    Unknown = 0,
    ProcessSensor = 1,
    FileSensor = 2,
    NetworkSensor = 3,
    RegistrySensor = 4,
    DetectionEngine = 5,
    PolicyEngine = 6,
    ServiceSelf = 7,
    UpdateSystem = 8,
    UserInterface = 9,
}

public enum EventSeverity
{
    Informational = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4,
}

/// <summary>
/// How much the receiving component may rely on the event. Locally originated data defaults to
/// <see cref="Unverified"/>; only the privileged service may raise trust after independent verification.
/// </summary>
public enum EventTrust
{
    Unverified = 0,
    SensorAttested = 1,
    ServiceVerified = 2,
}

/// <summary>
/// Versioned, immutable security event record. Every event crossing a component boundary uses this shape.
/// Instances must pass <see cref="SecurityEventValidator"/> before being queued, stored or acted upon.
/// </summary>
public sealed record SecurityEvent
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public required Guid EventId { get; init; }

    /// <summary>Observation time. Must carry a zero UTC offset.</summary>
    public required DateTimeOffset ObservedAtUtc { get; init; }

    /// <summary>Per-producer monotonically increasing number, used to detect gaps (dropped or suppressed events).</summary>
    public required long Sequence { get; init; }

    public required EventSource Source { get; init; }

    /// <summary>Dotted lowercase kind, e.g. <c>process.start</c>.</summary>
    public required string Kind { get; init; }

    public EventSeverity Severity { get; init; } = EventSeverity.Informational;

    public EventTrust Trust { get; init; } = EventTrust.Unverified;

    /// <summary>Primary subject (path, image name, address). Treated as untrusted display data.</summary>
    public string? Subject { get; init; }

    public IReadOnlyDictionary<string, string> Attributes { get; init; } = EmptyAttributes;

    private static readonly Dictionary<string, string> EmptyAttributes = new();
}
