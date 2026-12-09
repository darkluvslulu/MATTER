using System;
using Matter.Contracts;
using Matter.ProcessIntelligence;

namespace Matter.Detection;

/// <summary>A typed view of one telemetry event, joined with process intelligence where it applies.</summary>
public abstract record DetectionInput
{
    public required TelemetryEvent Event { get; init; }

    public abstract DetectionInputKind Kind { get; }

    /// <summary>Event time. Rules use this and never the wall clock, so evaluation is repeatable.</summary>
    public DateTimeOffset Time => Event.SourceTimeUtc;
}

public sealed record ProcessStartInput : DetectionInput
{
    public override DetectionInputKind Kind => DetectionInputKind.ProcessStarted;

    public required ProcessView Process { get; init; }

    /// <summary>Descriptive relationship context. Null if the process could not be described.</summary>
    public RelationshipContext? Relationship { get; init; }

    /// <summary>True when the process already existed when collection began. Not a new execution.</summary>
    public bool IsBaseline { get; init; }
}

public sealed record ProcessExitInput : DetectionInput
{
    public override DetectionInputKind Kind => DetectionInputKind.ProcessExited;

    public required ProcessIdentity Identity { get; init; }

    public ProcessView? Process { get; init; }
}

public sealed record ProcessEnrichedInput : DetectionInput
{
    public override DetectionInputKind Kind => DetectionInputKind.ProcessEnriched;

    public required ProcessView Process { get; init; }

    public RelationshipContext? Relationship { get; init; }

    public required ProcessEnrichedPayload Metadata { get; init; }
}

public sealed record ServiceInstalledInput : DetectionInput
{
    public override DetectionInputKind Kind => DetectionInputKind.ServiceInstalled;

    public required ServiceInstalledPayload Service { get; init; }
}

public sealed record ScheduledTaskInput : DetectionInput
{
    public override DetectionInputKind Kind => DetectionInputKind.ScheduledTaskChanged;

    public required ScheduledTaskChangedPayload Task { get; init; }
}

public sealed record LogonInput : DetectionInput
{
    public override DetectionInputKind Kind => DetectionInputKind.Logon;

    public required LogonPayload Logon { get; init; }
}
