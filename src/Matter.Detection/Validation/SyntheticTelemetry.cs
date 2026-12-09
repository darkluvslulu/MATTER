using System;
using System.Buffers.Binary;
using Matter.Contracts;

namespace Matter.Detection.Validation;

/// <summary>
/// Builds deterministic, clearly synthetic telemetry for rule validation. Every event carries the Synthetic source so
/// nothing built here can be mistaken for an observation of a real endpoint. Event ids are sequential, not random.
/// </summary>
public sealed class SyntheticTelemetry
{
    public static readonly DateTimeOffset Origin = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Epoch = Guid.Parse("5eed5eed-5eed-5eed-5eed-5eed5eed5eed");
    private long _counter;

    public static DateTimeOffset At(double seconds) => Origin.AddSeconds(seconds);

    public static ProcessIdentity Id(int processId, double startSeconds) => new() { ProcessId = processId, StartTimeUtc = At(startSeconds) };

    public ProcessedTelemetry Start(int processId, double startSeconds, int? parentProcessId = null, string? imagePath = null, bool baseline = false, double? atSeconds = null) =>
        Wrap(Id(processId, startSeconds), new ProcessStartedPayload { ImagePath = imagePath, ParentProcessId = parentProcessId, IsBaseline = baseline }, atSeconds ?? startSeconds);

    public ProcessedTelemetry Exit(int processId, double startSeconds, double exitSeconds) =>
        Wrap(Id(processId, startSeconds), new ProcessExitedPayload(), exitSeconds);

    public ProcessedTelemetry Enriched(int processId, double startSeconds, ProcessEnrichedPayload payload, double atSeconds) =>
        Wrap(Id(processId, startSeconds), payload, atSeconds);

    public ProcessedTelemetry ServiceInstalled(string serviceName, string? imagePath, double atSeconds) =>
        Wrap(null, new ServiceInstalledPayload { ServiceName = serviceName, ImagePath = imagePath }, atSeconds);

    public ProcessedTelemetry Logon(LogonOutcome outcome, int logonType, double atSeconds) =>
        Wrap(null, new LogonPayload { Outcome = outcome, LogonType = logonType }, atSeconds);

    private ProcessedTelemetry Wrap(ProcessIdentity? subject, TelemetryPayload payload, double seconds)
    {
        var n = ++_counter;
        Span<byte> bytes = stackalloc byte[16];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, n);
        var time = At(seconds);
        return new ProcessedTelemetry
        {
            ProcessedAtUtc = time,
            Event = new TelemetryEvent
            {
                EventId = new Guid(bytes),
                DedupKey = $"synthetic:{n}",
                Provenance = new TelemetryProvenance
                {
                    CollectorId = "matter.synthetic",
                    CollectorVersion = "1",
                    Source = TelemetrySource.Synthetic,
                    Mechanism = "synthetic-validation-scenario",
                    TimeBasis = TimeBasis.Source,
                },
                CollectorEpoch = Epoch,
                CollectorSequence = n,
                SourceTimeUtc = time,
                CollectedAtUtc = time,
                Subject = subject,
                Payload = payload,
            },
        };
    }
}
