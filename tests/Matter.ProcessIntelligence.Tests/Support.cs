using System;
using System.Collections.Generic;
using Matter.Contracts;
using Matter.ProcessIntelligence;
using Matter.Telemetry;

namespace Matter.ProcessIntelligence.Tests;

internal sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _now = T.Zero;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>Deterministic time and event builders. All times are seconds after a fixed origin.</summary>
internal static class T
{
    public static readonly DateTimeOffset Zero = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static DateTimeOffset At(int seconds) => Zero.AddSeconds(seconds);

    public static ProcessIdentity Id(int pid, int startSeconds) => new() { ProcessId = pid, StartTimeUtc = At(startSeconds) };

    private static long _sequence;

    private static ProcessedTelemetry Wrap(ProcessIdentity subject, TelemetryPayload payload, DateTimeOffset time) => new()
    {
        ProcessedAtUtc = time,
        Event = new TelemetryEvent
        {
            EventId = Guid.NewGuid(),
            DedupKey = $"t:{System.Threading.Interlocked.Increment(ref _sequence)}",
            Provenance = new TelemetryProvenance { CollectorId = "test", CollectorVersion = "1", Source = TelemetrySource.Synthetic, Mechanism = "test", TimeBasis = TimeBasis.Source },
            CollectorEpoch = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            CollectorSequence = System.Threading.Interlocked.Increment(ref _sequence),
            SourceTimeUtc = time,
            CollectedAtUtc = time,
            Subject = subject,
            Payload = payload,
        },
    };

    public static ProcessedTelemetry Start(int pid, int startSeconds, int? ppid = null, string? path = null, bool baseline = false)
        => Wrap(Id(pid, startSeconds), new ProcessStartedPayload { ImagePath = path, ParentProcessId = ppid, IsBaseline = baseline }, At(startSeconds));

    public static ProcessedTelemetry Exit(int pid, int startSeconds, int exitSeconds)
        => Wrap(Id(pid, startSeconds), new ProcessExitedPayload(), At(exitSeconds));

    public static ProcessedTelemetry Enriched(int pid, int startSeconds, ProcessEnrichedPayload payload, int atSeconds = 0)
        => Wrap(Id(pid, startSeconds), payload, At(Math.Max(atSeconds, startSeconds)));

    public static ProcessedTelemetry NoSubject(TelemetryPayload payload)
    {
        var w = Wrap(Id(1, 0), payload, At(0));
        return w with { Event = w.Event with { Subject = null } };
    }

    public static ProcessEnrichedPayload Meta(
        string? path = null,
        string? sha = null,
        string? sid = null,
        IntegrityLevel integrity = IntegrityLevel.Unknown,
        MetadataState security = MetadataState.Available)
        => new()
        {
            ImagePathState = path is null ? MetadataState.NotRequested : MetadataState.Available,
            ImagePath = path,
            Hash = sha is null ? new FileHashInfo { State = MetadataState.Skipped } : new FileHashInfo { State = MetadataState.Available, Sha256 = sha, FileLength = 1 },
            Signature = new SignatureInfo { State = MetadataState.Unsupported },
            Security = security == MetadataState.Available
                ? new SecurityContextInfo { State = MetadataState.Available, UserSid = sid, Integrity = integrity }
                : new SecurityContextInfo { State = security },
            CommandLine = new CommandLineInfo { State = MetadataState.NotRequested },
        };

    public static string Hash(char c) => new(c, 64);
}

internal sealed class RecordingScheduler : IEnrichmentScheduler
{
    public List<(ProcessIdentity Id, string? Path)> Requests { get; } = [];

    public bool Accept { get; set; } = true;

    public bool TrySchedule(ProcessIdentity identity, string? imagePath)
    {
        Requests.Add((identity, imagePath));
        return Accept;
    }
}

internal sealed class CaptureIngress : ITelemetryIngress
{
    public List<TelemetryEvent> Events { get; } = [];

    public double PressureValue { get; set; }

    public double Pressure => PressureValue;

    public bool TryEnqueue(TelemetryEvent telemetryEvent, TelemetryPriority priority)
    {
        Events.Add(telemetryEvent);
        return true;
    }
}
