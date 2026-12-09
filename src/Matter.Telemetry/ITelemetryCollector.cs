using System;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;

namespace Matter.Telemetry;

/// <summary>Static identity of a collector. The framework, not the collector, stamps this into every event.</summary>
public sealed record CollectorDescriptor(string Id, string Version, TelemetrySource Source, string Mechanism);

/// <summary>What a collector observed. Identity, sequence and provenance are added by the framework.</summary>
public sealed record TelemetryDraft
{
    public required string DedupKey { get; init; }

    public required DateTimeOffset SourceTimeUtc { get; init; }

    public required TimeBasis TimeBasis { get; init; }

    public long? SourceRecordId { get; init; }

    public ProcessIdentity? Subject { get; init; }

    public required TelemetryPayload Payload { get; init; }
}

public enum EmitOutcome
{
    Accepted = 0,
    DroppedQueueFull = 1,
}

/// <summary>The only way a collector can hand data to the pipeline. It never blocks.</summary>
public interface ITelemetryContext
{
    string CollectorId { get; }

    /// <summary>Queue fullness, 0 to 1. Polling collectors should slow down as it approaches 1.</summary>
    double Pressure { get; }

    TimeProvider Time { get; }

    ICheckpointStore Checkpoints { get; }

    EmitOutcome Emit(TelemetryDraft draft);
}

public interface ITelemetryCollector
{
    CollectorDescriptor Descriptor { get; }

    /// <summary>Runs until cancelled. Returning normally means the collector finished; throwing means it failed.</summary>
    Task RunAsync(ITelemetryContext context, CancellationToken cancellationToken);
}

/// <summary>The source is absent, disabled or needs privilege MATTER does not have. Not retried quickly and never escalated.</summary>
public sealed class SourceUnavailableException : Exception
{
    public SourceUnavailableException()
    {
    }

    public SourceUnavailableException(string message)
        : base(message)
    {
    }

    public SourceUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
