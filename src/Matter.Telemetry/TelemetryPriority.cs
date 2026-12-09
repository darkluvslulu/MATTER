using Matter.Contracts;

namespace Matter.Telemetry;

/// <summary>
/// Shedding class. Each class has its own bounded queue, so a flood of low-value events can never displace
/// events of a higher class.
/// </summary>
public enum TelemetryPriority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Critical = 3,
}

public static class TelemetryPriorities
{
    public const int Count = 4;

    /// <summary>Gap records are Critical: losing the record of a loss would hide the loss itself.</summary>
    public static TelemetryPriority For(TelemetryPayload payload)
    {
        System.ArgumentNullException.ThrowIfNull(payload);
        return payload switch
        {
            CollectionGapPayload => TelemetryPriority.Critical,
            ServiceInstalledPayload => TelemetryPriority.High,
            ScheduledTaskChangedPayload => TelemetryPriority.High,
            LogonPayload { Outcome: LogonOutcome.Failed } => TelemetryPriority.High,
            ProcessStartedPayload => TelemetryPriority.Normal,
            LogonPayload => TelemetryPriority.Low,
            ProcessExitedPayload => TelemetryPriority.Low,
            _ => TelemetryPriority.Normal,
        };
    }
}
