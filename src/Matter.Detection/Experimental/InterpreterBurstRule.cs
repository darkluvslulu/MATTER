using System;
using System.Collections.Generic;
using System.Globalization;
using Matter.Detection.Validation;
using Matter.ProcessIntelligence;

namespace Matter.Detection.Experimental;

/// <summary>
/// EXPERIMENTAL. Describes one process starting many script interpreters in a short time. A time-window correlation
/// over process starts. Build systems, installers and administration tools do this routinely.
/// </summary>
public sealed class InterpreterBurstRule : TypedDetectionRule<ProcessStartInput>
{
    public const string RuleId = "MATTER.EXP.PROC.0002";
    public const int Threshold = 8;
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(60);

    public static readonly RuleManifest Definition = new()
    {
        Id = RuleId,
        Version = new Version(0, 1, 0),
        Title = $"{DetectionText.ExperimentalLabel} Burst of script interpreters from one parent",
        Description = $"One observed parent process started at least {Threshold} script interpreters within {Window.TotalSeconds:0} seconds.",
        Rationale = "Automated tooling and some malicious scripts both start interpreters in quick succession. The rate is recorded as context and carries low confidence on its own.",
        Author = "MATTER contributors (synthetic validation only)",
        Maturity = RuleMaturity.Experimental,
        Inputs = [DetectionInputKind.ProcessStarted],
        MaxSeverity = DetectionSeverity.Medium,
        MaxConfidence = DetectionConfidence.Low,
        KnownLimitations =
        [
            $"The threshold ({Threshold} in {Window.TotalSeconds:0} seconds) is a placeholder chosen for synthetic testing, not derived from measurement of real systems.",
            "Build systems, installers, test runners and administration scripts commonly exceed it.",
            "Counts only parents that were observed. Starts under an unobserved parent are not counted.",
            "Counts starts by file name role. Renamed interpreters are missed; unrelated tools with an interpreter's name are counted.",
            "Starts are observed by periodic snapshot, so very short-lived interpreters can be missed and counts can be low.",
            "Counting state is bounded; under heavy churn the least recently seen parents are forgotten and a burst can be missed.",
        ],
        Budget = new RuleBudget { MaxWorkUnitsPerEvaluation = 60, MaxStateEntries = 512 * 32 },
    };

    private static readonly Lazy<RuleValidationPack> Pack = new(BuildPack);

    public override RuleManifest Manifest => Definition;

    public override RuleValidationPack Validation => Pack.Value;

    protected override void EvaluateTyped(RuleContext context, ProcessStartInput input)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(input);
        if (input.IsBaseline || input.Relationship is not { Role: ProcessRole.ScriptInterpreter } rel || input.Process.Parent is not { } parent)
        {
            return;
        }

        var counter = context.State.Counter("interpreter-starts", Window, maxKeys: 512, maxEventsPerKey: 32);
        context.Charge(2);
        var key = $"parent:{parent.ProcessId}:{parent.StartTimeUtc.UtcTicks}";
        var seen = counter.Record(key, input.Time);
        if (seen.Ignored || seen.Count < Threshold)
        {
            return;
        }

        var evidence = new List<EvidenceItem>
        {
            new()
            {
                Code = "INTERPRETER_BURST",
                Description = $"{seen.Count} script interpreters started by one parent within {Window.TotalSeconds:0} seconds.",
                Points = 20 + Math.Min(5, seen.Count - Threshold),
                Facts =
                [
                    new EvidenceFact("count", seen.Count.ToString(CultureInfo.InvariantCulture)),
                    new EvidenceFact("window_seconds", Window.TotalSeconds.ToString("0", CultureInfo.InvariantCulture)),
                    new EvidenceFact("first_start_utc", seen.Earliest.ToString("O", CultureInfo.InvariantCulture)),
                    new EvidenceFact("last_start_utc", seen.Latest.ToString("O", CultureInfo.InvariantCulture)),
                ],
            },
        };

        var parentWritable = rel.ParentLocation?.IsUserWritableOrRemote() == true;
        if (parentWritable)
        {
            evidence.Add(new EvidenceItem
            {
                Code = "PARENT_USER_WRITABLE",
                Description = "The parent runs from a location an ordinary user can write to.",
                Points = 10,
                Facts = [new EvidenceFact("parent_location", rel.ParentLocation.ToString()!)],
            });
        }

        context.Emit(new Finding
        {
            DedupKey = key,
            Summary = "One process started many script interpreters in a short time.",
            Severity = parentWritable ? DetectionSeverity.Medium : DetectionSeverity.Low,
            Confidence = DetectionConfidence.Low,
            Evidence = evidence,
            Subject = parent,
            DataQualityNotes = ["Rate-based. Compare against the parent's normal behaviour before reading anything into it."],
        });
    }

    private static RuleValidationPack BuildPack()
    {
        static IReadOnlyList<Matter.Contracts.ProcessedTelemetry> Burst(SyntheticTelemetry t, string parentPath, int count, double spacing, double firstAt = 10)
        {
            var list = new List<Matter.Contracts.ProcessedTelemetry> { t.Start(100, 0, 4, parentPath) };
            for (var i = 0; i < count; i++)
            {
                list.Add(t.Start(200 + i, firstAt + (i * spacing), 100, Paths.Cmd));
            }

            return list;
        }

        var cases = new List<DetectionCase>();
        var t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "ten-interpreters-in-27-seconds-from-temp-parent",
            Kind = CaseKind.Positive,
            Description = "A parent in a temporary folder starts ten interpreters three seconds apart. Alerts begin at the eighth and merge.",
            Events = Burst(t, Paths.TempTool, 10, 3),
            Expected =
            [
                new ExpectedAlert
                {
                    EvidenceCodes = ["INTERPRETER_BURST", "PARENT_USER_WRITABLE"],
                    Severity = DetectionSeverity.Medium,
                    Confidence = DetectionConfidence.Low,
                    MinScore = 30,
                    MaxScore = 40,
                    Occurrences = 3,
                },
            ],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "eight-interpreters-from-program-files-parent",
            Kind = CaseKind.Positive,
            Description = "The threshold is met by a parent in Program Files: lower severity, no location evidence.",
            Events = Burst(t, Paths.DotNet, 8, 5),
            Expected =
            [
                new ExpectedAlert
                {
                    EvidenceCodes = ["INTERPRETER_BURST"],
                    AbsentEvidenceCodes = ["PARENT_USER_WRITABLE"],
                    Severity = DetectionSeverity.Low,
                    Confidence = DetectionConfidence.Low,
                    MinScore = 20,
                    MaxScore = 20,
                    Occurrences = 1,
                },
            ],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "seven-interpreters-below-threshold",
            Kind = CaseKind.Negative,
            Description = "One short of the threshold.",
            Events = Burst(t, Paths.TempTool, 7, 3),
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "ten-interpreters-spread-over-twenty-minutes",
            Kind = CaseKind.Negative,
            Description = "A steady rate that never puts eight inside one window.",
            Events = Burst(t, Paths.TempTool, 10, 120),
        });

        t = new SyntheticTelemetry();
        var baseline = new List<Matter.Contracts.ProcessedTelemetry> { t.Start(100, -900, 4, Paths.TempTool, baseline: true, atSeconds: 0) };
        for (var i = 0; i < 10; i++)
        {
            baseline.Add(t.Start(200 + i, -800 + i, 100, Paths.Cmd, baseline: true, atSeconds: 0));
        }

        cases.Add(new DetectionCase
        {
            Name = "baseline-interpreters-are-not-a-burst",
            Kind = CaseKind.Negative,
            Description = "Interpreters that already existed when collection began were not started in a burst.",
            Events = baseline,
        });

        t = new SyntheticTelemetry();
        var late = new List<Matter.Contracts.ProcessedTelemetry> { t.Start(100, -1000, 4, Paths.TempTool) };
        for (var i = 0; i < 7; i++)
        {
            late.Add(t.Start(200 + i, 10 + i, 100, Paths.Cmd));
        }

        late.Add(t.Start(300, -600, 100, Paths.Cmd));
        cases.Add(new DetectionCase
        {
            Name = "late-old-event-does-not-inflate-the-window",
            Kind = CaseKind.Regression,
            Description = "A start that happened ten minutes before the others but was delivered late must not count toward the burst.",
            RegressionReference = "Window counters must ignore events older than the window rather than counting them.",
            Events = late,
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "different-parents-are-counted-separately",
            Kind = CaseKind.Regression,
            Description = "Eight interpreters spread across two parents, four each, is not a burst from one parent.",
            RegressionReference = "Counts must be keyed by parent identity, not shared across parents.",
            Events =
            [
                t.Start(100, 0, 4, Paths.TempTool),
                t.Start(101, 0, 4, Paths.TempTool),
                .. Enumerable4(t, 100, 0),
                .. Enumerable4(t, 101, 50),
            ],
        });

        return new RuleValidationPack
        {
            Cases = cases,
            KnownFalsePositives =
            [
                new KnownFalsePositive(ScenarioNames.BuildSystemSpawnsManyShells, "Build tools legitimately start many shells in a short time."),
            ],
        };
    }

    private static IEnumerable<Matter.Contracts.ProcessedTelemetry> Enumerable4(SyntheticTelemetry t, int parentPid, int baseId)
    {
        for (var i = 0; i < 4; i++)
        {
            yield return t.Start(baseId + 500 + i, 10 + i, parentPid, Paths.Cmd);
        }
    }
}
