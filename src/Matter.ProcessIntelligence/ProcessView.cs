using System;
using System.Collections.Generic;
using Matter.Contracts;

namespace Matter.ProcessIntelligence;

public enum ParentResolution
{
    /// <summary>No parent id was reported, or it was zero (system processes) or the process's own id.</summary>
    NoParentReported = 0,

    /// <summary>A tracked process with the reported id existed, started no later than the child, and was not known to have exited earlier.</summary>
    Resolved = 1,

    /// <summary>The reported parent is not in the table. It may have exited, been inaccessible, or its start event may be missing or late.</summary>
    NotObserved = 2,

    /// <summary>The reported id is now held by a process that started after the child, so the real parent has gone and its id was reused.</summary>
    PidReused = 3,
}

public enum ProcessOrigin
{
    /// <summary>Seen appearing after collection began.</summary>
    Discovered = 0,

    /// <summary>Already running when collection began; creation was not observed.</summary>
    Baseline = 1,

    /// <summary>Known only from a metadata event; the start event was not seen.</summary>
    FirstSeenViaEnrichment = 2,
}

public enum ExitKind
{
    NotExited = 0,

    /// <summary>An exit event was received. For snapshot sources the time is when the exit was noticed, not when it happened.</summary>
    Observed = 1,

    /// <summary>The exit was never reported; it is inferred because the process id was taken by a later process.</summary>
    Inferred = 2,
}

public enum EnrichmentStatus
{
    NotScheduled = 0,
    Scheduled = 1,
    Dropped = 2,
    Completed = 3,
}

public enum ImageConflictKind
{
    PathDiffers = 0,
    HashDiffers = 1,
}

/// <summary>
/// Two observations of the same process identity disagreed about its image. A process normally keeps one image for
/// its whole life, so this is a fact worth analysing; it is not a verdict and has benign causes (path
/// normalisation differences between sources, for example).
/// </summary>
public sealed record ImageConflict(DateTimeOffset ObservedAtUtc, ImageConflictKind Kind, string? FirstValue, string? ObservedValue);

/// <summary>Immutable snapshot of what is known about one process identity.</summary>
public sealed record ProcessView
{
    public required ProcessIdentity Identity { get; init; }

    public int? ReportedParentProcessId { get; init; }

    public ProcessIdentity? Parent { get; init; }

    public ParentResolution ParentResolution { get; init; }

    public string? ImagePath { get; init; }

    public ProcessOrigin Origin { get; init; }

    public ExitKind Exit { get; init; }

    public DateTimeOffset? ExitedAtUtc { get; init; }

    public ProcessEnrichedPayload? Metadata { get; init; }

    public EnrichmentStatus Enrichment { get; init; }

    public IReadOnlyList<ImageConflict> ImageConflicts { get; init; } = [];

    public int ChildCount { get; init; }

    /// <summary>Children not linked because the per-process child limit was reached.</summary>
    public int DroppedChildLinks { get; init; }

    public bool IsRunning => Exit == ExitKind.NotExited;
}

public enum AncestryEnd
{
    /// <summary>The oldest known ancestor reported no parent.</summary>
    Root = 0,
    ParentNotObserved = 1,
    ParentPidReused = 2,

    /// <summary>The parent was resolved earlier but has since been evicted from bounded history.</summary>
    AncestorNotRetained = 3,
    DepthLimit = 4,
    CycleDetected = 5,
}

/// <summary>The chain from a process (first) up to its oldest known ancestor (last).</summary>
public sealed record ProcessAncestry(IReadOnlyList<ProcessView> Chain, AncestryEnd End);
