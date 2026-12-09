using System.Linq;
using System;
using System.Collections.Generic;
using Matter.Contracts;
using Matter.Detection.Validation;
using Matter.ProcessIntelligence;

namespace Matter.Detection.Experimental;

/// <summary>
/// EXPERIMENTAL. Describes an Office application starting a script interpreter. This is a relationship worth a look,
/// not a verdict: macros and add-ins used by administrators do the same thing.
/// </summary>
public sealed class OfficeSpawnsScriptInterpreterRule : TypedDetectionRule<ProcessStartInput>
{
    public const string RuleId = "MATTER.EXP.PROC.0001";

    public static readonly RuleManifest Definition = new()
    {
        Id = RuleId,
        Version = new Version(0, 1, 0),
        Title = $"{DetectionText.ExperimentalLabel} Office application started a script interpreter",
        Description = "A process whose file name is a known Office application started a process whose file name is a known script interpreter.",
        Rationale = "Document-borne macros are a documented way to run scripts. The same relationship also occurs in legitimate automation, so this is recorded as context for review, not as evidence of an attack.",
        Author = "MATTER contributors (synthetic validation only)",
        Maturity = RuleMaturity.Experimental,
        Inputs = [DetectionInputKind.ProcessStarted],
        MaxSeverity = DetectionSeverity.High,
        MaxConfidence = DetectionConfidence.Medium,
        KnownLimitations =
        [
            "Roles come from file names, which anyone can copy. A matching name does not identify the real application.",
            "Needs the parent to have been observed. A parent started before collection began is seen only if the baseline snapshot caught it.",
            "Reports the parent the operating system recorded, which is not necessarily the process that caused the start.",
            "Legitimate macros, add-ins and administrator automation raise this alert.",
            "Cannot see what the interpreter was asked to run: command lines are not collected.",
            "Does not cover interpreters or Office-like applications missing from the role catalogue.",
        ],
        Budget = new RuleBudget { MaxWorkUnitsPerEvaluation = 50, MaxStateEntries = 0 },
    };

    public override RuleManifest Manifest => Definition;

    public override RuleValidationPack Validation => Pack.Value;

    private static readonly Lazy<RuleValidationPack> Pack = new(BuildPack);

    protected override void EvaluateTyped(RuleContext context, ProcessStartInput input)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(input);
        if (input.IsBaseline || input.Relationship is not { } rel || input.Process.Parent is not { } parent
            || !rel.Tags.Contains(RelationshipTag.OfficeApplicationStartedScriptInterpreter))
        {
            return;
        }

        var parentView = context.GetProcess(parent);
        var evidence = new List<EvidenceItem>
        {
            new()
            {
                Code = "OFFICE_PARENT",
                Description = "The parent process has the file name of an Office application.",
                Points = 25,
                Facts = [new EvidenceFact("parent_image", ProcessRoleCatalog.FileNameOf(parentView?.ImagePath) ?? "unknown")],
            },
            new()
            {
                Code = "SCRIPT_INTERPRETER_CHILD",
                Description = "The child process has the file name of a script interpreter.",
                Points = 15,
                Facts = [new EvidenceFact("child_image", ProcessRoleCatalog.FileNameOf(input.Process.ImagePath) ?? "unknown")],
            },
        };

        var childWritable = rel.Location.IsUserWritableOrRemote();
        if (childWritable)
        {
            evidence.Add(new EvidenceItem
            {
                Code = "CHILD_IMAGE_USER_WRITABLE",
                Description = "The interpreter runs from a location an ordinary user can write to.",
                Points = 10,
                Facts = [new EvidenceFact("child_location", rel.Location.ToString())],
            });
        }
        else if (rel.Location == ImageLocationClass.SystemDirectory)
        {
            evidence.Add(new EvidenceItem
            {
                Code = "CHILD_IN_SYSTEM_DIRECTORY",
                Description = "The interpreter runs from the Windows system directory, as the genuine one does.",
                Points = -5,
            });
        }

        var raised = rel.Tags.Contains(RelationshipTag.IntegrityRaisedOverParent);
        if (raised)
        {
            evidence.Add(new EvidenceItem
            {
                Code = "INTEGRITY_RAISED",
                Description = "The child's integrity level is higher than its parent's.",
                Points = 15,
            });
        }

        var notes = new List<string>();
        var parentTrusted = rel.ParentLocation == ImageLocationClass.ProgramFiles;
        if (rel.ParentLocation?.IsUserWritableOrRemote() == true)
        {
            notes.Add("The parent has an Office file name but runs from a user-writable location; the name may be spoofed.");
        }

        context.Emit(new Finding
        {
            DedupKey = $"parent:{parent.ProcessId}:{parent.StartTimeUtc.UtcTicks}",
            Summary = "An Office application started a script interpreter.",
            Severity = childWritable || raised ? DetectionSeverity.High : DetectionSeverity.Medium,
            Confidence = parentTrusted ? DetectionConfidence.Medium : DetectionConfidence.Low,
            Evidence = evidence,
            Subject = input.Process.Identity,
            DataQualityNotes = notes,
        });
    }

    private static RuleValidationPack BuildPack()
    {
        static ExpectedAlert Expect(string[] codes, DetectionSeverity sev, DetectionConfidence conf, int min, int max, int occ = 1, string[]? absent = null) =>
            new() { EvidenceCodes = codes, Severity = sev, Confidence = conf, MinScore = min, MaxScore = max, Occurrences = occ, AbsentEvidenceCodes = absent ?? [] };

        var cases = new List<DetectionCase>();

        var t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "word-starts-powershell",
            Kind = CaseKind.Positive,
            Description = "Word runs from Program Files and starts the system PowerShell.",
            Events = [t.Start(100, 0, 4, Paths.Word), t.Start(200, 10, 100, Paths.PowerShell)],
            Expected = [Expect(["OFFICE_PARENT", "SCRIPT_INTERPRETER_CHILD", "CHILD_IN_SYSTEM_DIRECTORY"], DetectionSeverity.Medium, DetectionConfidence.Medium, 35, 35)],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "excel-starts-copied-interpreter-in-temp",
            Kind = CaseKind.Positive,
            Description = "Excel starts an interpreter binary that sits in a temporary folder, which raises severity but not confidence.",
            Events = [t.Start(100, 0, 4, Paths.Excel), t.Start(200, 10, 100, Paths.TempWScript)],
            Expected = [Expect(["OFFICE_PARENT", "SCRIPT_INTERPRETER_CHILD", "CHILD_IMAGE_USER_WRITABLE"], DetectionSeverity.High, DetectionConfidence.Medium, 50, 50, absent: ["CHILD_IN_SYSTEM_DIRECTORY"])],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "two-children-of-one-word-instance-are-one-alert",
            Kind = CaseKind.Positive,
            Description = "Two interpreters started by the same Word process are deduplicated into one alert with two occurrences.",
            Events = [t.Start(100, 0, 4, Paths.Word), t.Start(200, 10, 100, Paths.PowerShell), t.Start(201, 12, 100, Paths.Cmd)],
            Expected = [Expect(["OFFICE_PARENT", "SCRIPT_INTERPRETER_CHILD"], DetectionSeverity.Medium, DetectionConfidence.Medium, 35, 35, occ: 2)],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "word-starts-print-helper",
            Kind = CaseKind.Negative,
            Description = "Word starts a helper that is not a script interpreter.",
            Events = [t.Start(100, 0, 4, Paths.Word), t.Start(200, 10, 100, Paths.Spooler)],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "explorer-starts-powershell",
            Kind = CaseKind.Negative,
            Description = "A user starts PowerShell from the shell.",
            Events = [t.Start(100, 0, 4, Paths.Explorer), t.Start(200, 10, 100, Paths.PowerShell)],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "powershell-starts-word",
            Kind = CaseKind.Negative,
            Description = "The relationship in reverse: a script opens a document.",
            Events = [t.Start(100, 0, 4, Paths.PowerShell), t.Start(200, 10, 100, Paths.Word)],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "baseline-snapshot-is-not-a-new-execution",
            Kind = CaseKind.Negative,
            Description = "Both processes already existed when collection began.",
            Events = [t.Start(100, -500, 4, Paths.Word, baseline: true, atSeconds: 0), t.Start(200, -400, 100, Paths.PowerShell, baseline: true, atSeconds: 0)],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "parent-exited-before-child-started",
            Kind = CaseKind.Regression,
            Description = "The reported parent id belonged to a Word process that had already exited, so the id may now belong to something else. The child must not be attributed to the dead process.",
            RegressionReference = "ADR-0025: relationships must be keyed by process identity, never by id alone.",
            Events = [t.Start(100, 0, 4, Paths.Word), t.Exit(100, 0, 5), t.Start(200, 30, 100, Paths.PowerShell)],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "unobserved-parent-raises-nothing",
            Kind = CaseKind.Regression,
            Description = "A parent that was never observed carries no role, so no relationship may be asserted.",
            RegressionReference = "Missing data must not be treated as a match.",
            Events = [t.Start(200, 10, 999, Paths.PowerShell)],
        });

        return new RuleValidationPack
        {
            Cases = cases,
            KnownFalsePositives =
            [
                new KnownFalsePositive(ScenarioNames.AdminMacroRunsCScript, "A macro that runs the system script host is indistinguishable from this rule's point of view."),
            ],
        };
    }
}
