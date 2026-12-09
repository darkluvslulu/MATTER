namespace Matter.Detection;

/// <summary>
/// How much harm the described behaviour could represent if the finding is a true positive. Independent of
/// <see cref="DetectionConfidence"/>: a rule can describe potentially serious behaviour it is rarely sure about.
/// </summary>
public enum DetectionSeverity
{
    Informational = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4,
}

/// <summary>
/// How likely it is that the finding reflects the behaviour the rule describes, given the quality of the evidence.
/// It is not the likelihood of compromise. Independent of <see cref="DetectionSeverity"/>.
/// </summary>
public enum DetectionConfidence
{
    Low = 1,
    Medium = 2,
    High = 3,
}

/// <summary>Validation status of a rule. Nothing in this milestone can reach <see cref="IndependentlyValidated"/>.</summary>
public enum RuleMaturity
{
    /// <summary>Written and tested only against synthetic telemetry by its authors. Unreviewed by anyone independent.</summary>
    Experimental = 0,

    /// <summary>Reserved. Requires an independent validation process that does not exist yet, so the registry refuses it.</summary>
    IndependentlyValidated = 1,
}

public enum DetectionInputKind
{
    ProcessStarted = 1,
    ProcessExited = 2,
    ProcessEnriched = 3,
    ServiceInstalled = 4,
    ScheduledTaskChanged = 5,
    Logon = 6,
}

public enum AlertState
{
    /// <summary>Raised and not yet looked at.</summary>
    Open = 0,
    Acknowledged = 1,
    Dismissed = 2,
    Resolved = 3,

    /// <summary>Closed automatically after a period without recurrence. Not user-selectable.</summary>
    Expired = 4,
}

public enum DismissReason
{
    FalsePositive = 1,
    ExpectedBehaviour = 2,
    Duplicate = 3,
    Other = 4,
}

/// <summary>How the detection method works. There is intentionally only one value: no model is an authority.</summary>
public enum DetectionMethod
{
    DeterministicRule = 0,
}

public static class DetectionText
{
    public const string Interpretation =
        "A detection is evidence of behaviour that may warrant review. It is not proof of compromise, and MATTER takes no action on it automatically.";

    public const string ExperimentalLabel = "[EXPERIMENTAL]";
}
