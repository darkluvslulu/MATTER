using System;

namespace Matter.Detection;

/// <summary>Limits for the engine. Every collection the engine keeps is bounded by one of these.</summary>
public sealed record DetectionOptions
{
    public const int HardMaxRuleWorkUnits = 10_000;

    public const int HardMaxRuleStateEntries = 100_000;

    /// <summary>Work units all rules together may spend on one event. Rules later in order are skipped once it is spent.</summary>
    public int MaxWorkUnitsPerEvent { get; init; } = 5_000;

    public int MaxFindingsPerRuleEvaluation { get; init; } = 4;

    public int MaxEvidencePerFinding { get; init; } = 16;

    public int MaxFactsPerEvidence { get; init; } = 8;

    /// <summary>Longest text kept in summaries, descriptions and fact values. Longer text is truncated and counted.</summary>
    public int MaxTextLength { get; init; } = 512;

    /// <summary>Largest absolute value of points for one evidence item.</summary>
    public int MaxPointsPerEvidence { get; init; } = 25;

    /// <summary>Findings whose score is below this are not raised. Lets benign context offset weak evidence.</summary>
    public int MinScoreToAlert { get; init; } = 1;

    public int MaxAlerts { get; init; } = 1_000;

    /// <summary>Occurrences of the same finding within this event-time span are merged into one alert.</summary>
    public TimeSpan DedupWindow { get; init; } = TimeSpan.FromHours(1);

    /// <summary>An open or acknowledged alert with no recurrence for this long expires.</summary>
    public TimeSpan AlertLifetime { get; init; } = TimeSpan.FromDays(7);

    /// <summary>Closed alerts are removed this long after their last occurrence.</summary>
    public TimeSpan TerminalRetention { get; init; } = TimeSpan.FromDays(30);

    public int MaxHistoryPerAlert { get; init; } = 64;

    /// <summary>Event ids remembered to ignore redelivery.</summary>
    public int MaxRememberedEvents { get; init; } = 4_096;

    public int MaxProvenanceEvents { get; init; } = 8;

    /// <summary>A rule with this many faults in a row is quarantined until someone enables it again.</summary>
    public int MaxConsecutiveFaults { get; init; } = 3;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxWorkUnitsPerEvent, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxFindingsPerRuleEvaluation, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxEvidencePerFinding, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxFactsPerEvidence, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxTextLength, 16);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxPointsPerEvidence, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxAlerts, 1);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(DedupWindow, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(AlertLifetime, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(TerminalRetention, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxHistoryPerAlert, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxRememberedEvents, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxProvenanceEvents, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxConsecutiveFaults, 1);
    }
}
