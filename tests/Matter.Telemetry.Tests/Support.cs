using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Core;

namespace Matter.Telemetry.Tests;

/// <summary>Deterministic clock. Time only moves when a test advances it.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public ManualTimeProvider(DateTimeOffset? start = null) => _now = start ?? new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>Sink that records batches and can be told to fail, for storage-failure tests.</summary>
internal sealed class RecordingSink : ITelemetrySink
{
    private readonly List<ProcessedTelemetry> _all = [];

    public int FailuresRemaining { get; set; }

    public bool Throw { get; set; }

    public int Calls { get; private set; }

    public IReadOnlyList<ProcessedTelemetry> All => _all;

    public ValueTask<Result> WriteBatchAsync(IReadOnlyList<ProcessedTelemetry> batch, CancellationToken cancellationToken)
    {
        Calls++;
        if (Throw)
        {
            throw new InvalidOperationException("boom");
        }

        if (FailuresRemaining > 0)
        {
            FailuresRemaining--;
            return ValueTask.FromResult(Result.Failure(new OperationError("test.sink_down", "sink is down")));
        }

        _all.AddRange(batch);
        return ValueTask.FromResult(Result.Success());
    }
}

internal static class Make
{
    public static readonly DateTimeOffset Base = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly Guid Epoch = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public static TelemetryEvent Event(
        long sequence,
        string? dedup = null,
        TimeSpan? sourceOffset = null,
        TelemetryPayload? payload = null,
        string collector = "synthetic",
        Guid? epoch = null,
        TimeBasis basis = TimeBasis.Source,
        DateTimeOffset? collectedAt = null)
    {
        var source = Base + (sourceOffset ?? TimeSpan.Zero);
        return new TelemetryEvent
        {
            EventId = Guid.NewGuid(),
            DedupKey = dedup ?? $"{collector}:{epoch ?? Epoch}:{sequence}",
            Provenance = new TelemetryProvenance
            {
                CollectorId = collector,
                CollectorVersion = "1",
                Source = TelemetrySource.Synthetic,
                Mechanism = "test",
                TimeBasis = basis,
            },
            CollectorEpoch = epoch ?? Epoch,
            CollectorSequence = sequence,
            SourceTimeUtc = source,
            CollectedAtUtc = collectedAt ?? source,
            Payload = payload ?? new ProcessExitedPayload(),
        };
    }

    public static TelemetryOptions Options(
        int low = 1000,
        int normal = 1000,
        int high = 1000,
        int critical = 100,
        int batch = 100) => new()
        {
            LowCapacity = low,
            NormalCapacity = normal,
            HighCapacity = high,
            CriticalCapacity = critical,
            BatchSize = batch,
            ReorderWindow = TimeSpan.FromSeconds(2),
            Validation = new TelemetryValidationOptions { AllowSyntheticSource = true },
        };

    public static Task NoDelay(TimeSpan _, CancellationToken __) => Task.CompletedTask;

    public static TelemetryPayload Service(string name = "svc") => new ServiceInstalledPayload { ServiceName = name };

    public static TelemetryPayload Logon(LogonOutcome o) => new LogonPayload { Outcome = o, LogonType = 3 };
}
