using System;
using Matter.Contracts;

namespace Matter.Telemetry;

/// <summary>Tunable limits for the telemetry pipeline. Every buffer in the pipeline is bounded by one of these values.</summary>
public sealed record TelemetryOptions
{
    public int CriticalCapacity { get; init; } = 256;

    public int HighCapacity { get; init; } = 4096;

    public int NormalCapacity { get; init; } = 8192;

    public int LowCapacity { get; init; } = 8192;

    /// <summary>How long an event is held so that events that arrive slightly out of order can be put in order.</summary>
    public TimeSpan ReorderWindow { get; init; } = TimeSpan.FromSeconds(2);

    public int MaxReorderBuffer { get; init; } = 4096;

    public int DedupCapacity { get; init; } = 65536;

    public TimeSpan DedupTtl { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Events collected later than this after their source time are marked as delayed.</summary>
    public TimeSpan DelayedThreshold { get; init; } = TimeSpan.FromSeconds(30);

    public int BatchSize { get; init; } = 256;

    public int MaxSinkAttempts { get; init; } = 3;

    public TimeSpan SinkRetryDelay { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>How long after a loss the pipeline reports Degraded.</summary>
    public TimeSpan DegradedWindow { get; init; } = TimeSpan.FromMinutes(5);

    public int MaxTrackedStreams { get; init; } = 1024;

    public int MaxDroppedSequencesPerStream { get; init; } = 8192;

    public TelemetryValidationOptions Validation { get; init; } = new();

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(CriticalCapacity, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(HighCapacity, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(NormalCapacity, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(LowCapacity, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxReorderBuffer, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(DedupCapacity, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(BatchSize, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxSinkAttempts, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxTrackedStreams, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxDroppedSequencesPerStream, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(ReorderWindow, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(DedupTtl, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(DelayedThreshold, TimeSpan.Zero);
    }
}
