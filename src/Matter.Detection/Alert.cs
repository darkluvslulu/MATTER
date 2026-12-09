using System;
using System.Collections.Generic;
using Matter.Contracts;

namespace Matter.Detection;

public sealed record AlertTransition(DateTimeOffset AtUtc, AlertState From, AlertState To, string Actor, string? Note, DismissReason? Reason);

public sealed record CollectorReference(string CollectorId, string CollectorVersion, TelemetrySource Source, string Mechanism);

/// <summary>Where a detection came from: the rule, the engine and the telemetry that fed it.</summary>
public sealed record DetectionProvenance
{
    public required string EngineVersion { get; init; }

    public required int EngineApiVersion { get; init; }

    public required string RuleId { get; init; }

    public required Version RuleVersion { get; init; }

    public required string RuleFingerprint { get; init; }

    public required RuleMaturity RuleMaturity { get; init; }

    public DetectionMethod Method { get; init; } = DetectionMethod.DeterministicRule;

    /// <summary>The first and most recent contributing events, bounded. Not every event of a long-running alert.</summary>
    public required IReadOnlyList<Guid> InputEventIds { get; init; }

    public required IReadOnlyList<CollectorReference> Collectors { get; init; }

    /// <summary>True when any contributing event came from the synthetic source. Such an alert says nothing about a real endpoint.</summary>
    public required bool IncludesSyntheticTelemetry { get; init; }

    public required int WorkUnitsUsed { get; init; }

    public required DateTimeOffset EvaluatedAtUtc { get; init; }
}

/// <summary>An immutable snapshot of one alert. Obtaining it never lets a caller change the engine's copy.</summary>
public sealed record Alert
{
    public required string AlertId { get; init; }

    public required long Sequence { get; init; }

    public required string DedupKey { get; init; }

    public required AlertState State { get; init; }

    public DismissReason? DismissReason { get; init; }

    public required DetectionSeverity Severity { get; init; }

    public required DetectionConfidence Confidence { get; init; }

    /// <summary>Sum of evidence points, clamped to 0 through 100. An aid to explanation. Neither severity nor confidence is computed from it.</summary>
    public required int Score { get; init; }

    public required string Summary { get; init; }

    public required IReadOnlyList<EvidenceItem> Evidence { get; init; }

    public IReadOnlyList<string> DataQualityNotes { get; init; } = [];

    public ProcessIdentity? Subject { get; init; }

    public required DateTimeOffset FirstSeenUtc { get; init; }

    public required DateTimeOffset LastSeenUtc { get; init; }

    /// <summary>Qualifying inputs merged into this alert while it was active.</summary>
    public required int Occurrences { get; init; }

    /// <summary>Recurrences seen after a dismissal as false positive or expected behaviour. Counted, not re-raised.</summary>
    public int SuppressedOccurrences { get; init; }

    public required DetectionProvenance Provenance { get; init; }

    public IReadOnlyList<AlertTransition> History { get; init; } = [];

    public static string Interpretation => DetectionText.Interpretation;
}
