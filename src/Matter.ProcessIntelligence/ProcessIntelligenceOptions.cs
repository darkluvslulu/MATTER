using System;

namespace Matter.ProcessIntelligence;

/// <summary>Limits for the process table. Every structure in the engine is bounded by one of these values.</summary>
public sealed record ProcessIntelligenceOptions
{
    /// <summary>Maximum number of processes believed to be running. Further processes are counted, not tracked.</summary>
    public int MaxTrackedProcesses { get; init; } = 20000;

    /// <summary>How many exited processes are remembered so late events and ancestry of short-lived children still resolve.</summary>
    public int MaxExitedProcesses { get; init; } = 5000;

    public TimeSpan ExitedRetention { get; init; } = TimeSpan.FromHours(1);

    public int MaxChildrenPerProcess { get; init; } = 256;

    /// <summary>Children whose parent has not been seen yet, kept so the link can be made if the parent event arrives late.</summary>
    public int MaxWaitingChildren { get; init; } = 2048;

    /// <summary>Exit events that arrived before the matching start.</summary>
    public int MaxPendingExits { get; init; } = 1024;

    public int MaxImageConflictsPerProcess { get; init; } = 4;

    public int MaxAncestryDepth { get; init; } = 64;

    /// <summary>Ask for metadata for processes that were already running when collection began.</summary>
    public bool EnrichBaseline { get; init; } = true;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxTrackedProcesses, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxExitedProcesses, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxChildrenPerProcess, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxWaitingChildren, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxPendingExits, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxImageConflictsPerProcess, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxAncestryDepth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(ExitedRetention, TimeSpan.Zero);
    }
}
