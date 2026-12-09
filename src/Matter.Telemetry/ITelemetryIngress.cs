using Matter.Contracts;

namespace Matter.Telemetry;

/// <summary>Producer side of the pipeline. Never blocks; a full queue drops the event and accounts for it.</summary>
public interface ITelemetryIngress
{
    double Pressure { get; }

    bool TryEnqueue(TelemetryEvent telemetryEvent, TelemetryPriority priority);
}
