using System.Collections.Generic;
using Matter.Contracts;

namespace Matter.Detection;

/// <summary>A named observation attached to evidence. Values come from telemetry already collected.</summary>
public sealed record EvidenceFact(string Name, string Value);

/// <summary>
/// One reason a finding was raised. Points feed the explainable score: positive points raise it, negative points
/// record benign context. The engine sums them; a rule cannot set the score directly.
/// </summary>
public sealed record EvidenceItem
{
    /// <summary>A stable machine-readable code, for example OFFICE_PARENT. Tests and expectations refer to it.</summary>
    public required string Code { get; init; }

    public required string Description { get; init; }

    public int Points { get; init; }

    public IReadOnlyList<EvidenceFact> Facts { get; init; } = [];
}

/// <summary>What a rule reports. The engine turns findings into alerts after checking and bounding them.</summary>
public sealed record Finding
{
    /// <summary>Identifies the thing the finding is about, within the rule. Findings with the same rule and key are deduplicated.</summary>
    public required string DedupKey { get; init; }

    public required string Summary { get; init; }

    public required DetectionSeverity Severity { get; init; }

    public required DetectionConfidence Confidence { get; init; }

    /// <summary>At least one item is required. A finding that cannot explain itself is rejected.</summary>
    public required IReadOnlyList<EvidenceItem> Evidence { get; init; }

    public ProcessIdentity? Subject { get; init; }

    /// <summary>Other events the finding relied on, beyond the input being evaluated. Recorded in provenance.</summary>
    public IReadOnlyList<TelemetryEvent> RelatedEvents { get; init; } = [];

    /// <summary>Reasons this particular finding is less reliable than usual, such as a missing parent.</summary>
    public IReadOnlyList<string> DataQualityNotes { get; init; } = [];
}
