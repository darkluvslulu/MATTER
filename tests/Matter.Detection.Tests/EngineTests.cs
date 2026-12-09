using System;
using System.Collections.Generic;
using System.Linq;
using Matter.Detection.Validation;
using Xunit;

namespace Matter.Detection.Tests;

public sealed class EngineTests
{
    [Fact]
    public void Rules_receive_only_the_input_kinds_they_subscribe_to()
    {
        var seen = new List<DetectionInputKind>();
        var rule = new TestRule(evaluate: (_, i) => seen.Add(i.Kind), manifest: m => m with { Inputs = [DetectionInputKind.ServiceInstalled] });
        var rig = new Rig(rules: rule);
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        rig.Feed(t.ServiceInstalled("s", @"C:\s.exe", 1));
        rig.Feed(t.Logon(Matter.Contracts.LogonOutcome.Succeeded, 2, 2));
        Assert.Equal([DetectionInputKind.ServiceInstalled], seen);
    }

    [Fact]
    public void Inputs_are_typed_and_carry_process_context()
    {
        ProcessStartInput? captured = null;
        var rule = new TestRule(evaluate: (_, i) => captured = i as ProcessStartInput ?? captured);
        var rig = new Rig(rules: rule);
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, 4, @"C:\Windows\explorer.exe"));
        rig.Feed(t.Start(2, 5, 1, @"C:\Windows\System32\cmd.exe"));
        Assert.NotNull(captured);
        Assert.Equal(2, captured.Process.Identity.ProcessId);
        Assert.Equal(1, captured.Process.Parent?.ProcessId);
        Assert.Equal(ProcessIntelligence.ProcessRole.ScriptInterpreter, captured.Relationship?.Role);
        Assert.False(captured.IsBaseline);
    }

    [Fact]
    public void Disabled_rules_are_not_evaluated_and_lose_their_state()
    {
        var calls = 0;
        var rule = new TestRule(evaluate: (c, _) =>
        {
            calls++;
            c.State.Counter("c", TimeSpan.FromMinutes(1), 4, 4).Record("k", c.Time);
        });
        var rig = new Rig(rules: rule);
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        Assert.Equal(1, calls);
        Assert.Equal(1, rig.Engine.GetRuleStatuses()[0].StateEntries);

        rig.Registry.Disable(rule.Manifest.Id);
        rig.Feed(t.Start(2, 1, null, @"C:\a.exe"));
        Assert.Equal(1, calls);
        Assert.Equal(0, rig.Engine.GetRuleStatuses()[0].StateEntries);
    }

    [Fact]
    public void Redelivered_events_are_evaluated_once()
    {
        var calls = 0;
        var rig = new Rig(rules: new TestRule(evaluate: (_, _) => calls++));
        var t = new SyntheticTelemetry();
        var e = t.Start(1, 0, null, @"C:\a.exe");
        rig.Feed(e);
        var again = rig.Engine.Evaluate(e);
        Assert.True(again.Duplicate);
        Assert.Equal(1, calls);
        Assert.Equal(1, rig.Engine.GetDiagnostics().DuplicateEvents);
    }

    [Fact]
    public void Events_the_engine_cannot_turn_into_input_are_counted_not_lost_silently()
    {
        var rig = new Rig(rules: new TestRule());
        var t = new SyntheticTelemetry();
        var noSubject = t.Start(1, 0, null, @"C:\a.exe");
        noSubject = noSubject with { Event = noSubject.Event with { Subject = null } };
        rig.Engine.Evaluate(noSubject);
        var gap = t.Logon(Matter.Contracts.LogonOutcome.Failed, 3, 1);
        gap = gap with { Event = gap.Event with { Payload = new Matter.Contracts.CollectionGapPayload { Reason = Matter.Contracts.CollectionGapReason.SequenceGap, AffectedCollectorId = "x" } } };
        rig.Engine.Evaluate(gap);
        var d = rig.Engine.GetDiagnostics();
        Assert.Equal(1, d.InputsUnavailable);
        Assert.Equal(1, d.NotApplicable);
    }

    [Fact]
    public void Findings_must_explain_themselves()
    {
        var emitted = 0;
        var rule = new TestRule(evaluate: (c, _) =>
        {
            emitted++;
            var f = TestRule.Simple($"k{emitted}");
            c.Emit(emitted switch
            {
                1 => f with { Evidence = [] },
                2 => f with { Evidence = [new EvidenceItem { Code = "X", Description = "x", Points = 26 }] },
                3 => f with { Evidence = [.. Enumerable.Range(0, 17).Select(i => new EvidenceItem { Code = "X" + i, Description = "x", Points = 1 })] },
                4 => f with { DedupKey = " " },
                5 => f with { Evidence = [new EvidenceItem { Code = "", Description = "x", Points = 1 }] },
                _ => f with { Evidence = [new EvidenceItem { Code = "X", Description = "x", Points = 5 }, new EvidenceItem { Code = "Y", Description = "benign", Points = -5 }] },
            });
        });
        var rig = new Rig(rules: rule);
        var t = new SyntheticTelemetry();
        for (var i = 0; i < 6; i++)
        {
            rig.Feed(t.Start(i + 1, i, null, @"C:\a.exe"));
        }

        var d = rig.Engine.GetDiagnostics();
        Assert.Empty(rig.Engine.GetAlerts());
        Assert.Equal(1, d.FindingsRejected["NoEvidence"]);
        Assert.Equal(2, d.FindingsRejected["InvalidEvidence"]);
        Assert.Equal(1, d.FindingsRejected["TooMuchEvidence"]);
        Assert.Equal(1, d.FindingsRejected["InvalidFinding"]);
        Assert.Equal(1, d.FindingsRejected["ScoreBelowThreshold"]);
        Assert.Equal(6, d.FindingsEmitted);
        Assert.Equal(0, d.FindingsAccepted);
    }

    [Fact]
    public void Severity_and_confidence_are_independent_and_neither_changes_the_score()
    {
        var n = 0;
        var rule = new TestRule(evaluate: (c, _) =>
        {
            n++;
            c.Emit(n == 1
                ? TestRule.Simple("a", 20, DetectionSeverity.High, DetectionConfidence.Low)
                : TestRule.Simple("b", 20, DetectionSeverity.Low, DetectionConfidence.Medium));
        });
        var rig = new Rig(rules: rule);
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        rig.Feed(t.Start(2, 1, null, @"C:\a.exe"));
        var alerts = rig.Engine.GetAlerts();
        Assert.Equal(2, alerts.Count);
        Assert.Equal((DetectionSeverity.High, DetectionConfidence.Low), (alerts[0].Severity, alerts[0].Confidence));
        Assert.Equal((DetectionSeverity.Low, DetectionConfidence.Medium), (alerts[1].Severity, alerts[1].Confidence));
        Assert.Equal(alerts[0].Score, alerts[1].Score);
    }

    [Fact]
    public void Claims_above_the_rules_declared_limits_are_clamped_and_counted()
    {
        var rule = new TestRule(
            evaluate: (c, _) => c.Emit(TestRule.Simple("a", 10, DetectionSeverity.Critical, DetectionConfidence.High)),
            manifest: m => m with { MaxSeverity = DetectionSeverity.Medium, MaxConfidence = DetectionConfidence.Medium });
        var rig = new Rig(rules: rule);
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        var a = Assert.Single(rig.Engine.GetAlerts());
        Assert.Equal(DetectionSeverity.Medium, a.Severity);
        Assert.Equal(DetectionConfidence.Medium, a.Confidence);
        var d = rig.Engine.GetDiagnostics();
        Assert.Equal(1, d.SeverityClamped);
        Assert.Equal(1, d.ConfidenceClamped);
    }

    [Fact]
    public void The_score_is_the_clamped_sum_of_evidence_and_benign_context_reduces_it()
    {
        var rule = new TestRule(evaluate: (c, i) =>
        {
            var big = i.Event.Subject!.ProcessId == 1;
            c.Emit(new Finding
            {
                DedupKey = big ? "big" : "net",
                Summary = "s",
                Severity = DetectionSeverity.Low,
                Confidence = DetectionConfidence.Low,
                Evidence = big
                    ? [.. Enumerable.Range(0, 8).Select(x => new EvidenceItem { Code = "E" + x, Description = "e", Points = 20 })]
                    : [new EvidenceItem { Code = "A", Description = "a", Points = 25 }, new EvidenceItem { Code = "B", Description = "b", Points = -10 }],
            });
        });
        var rig = new Rig(rules: rule);
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        rig.Feed(t.Start(2, 1, null, @"C:\a.exe"));
        var alerts = rig.Engine.GetAlerts();
        Assert.Equal(100, alerts[0].Score);
        Assert.Equal(15, alerts[1].Score);
    }

    [Fact]
    public void Long_text_is_truncated_and_counted()
    {
        var rule = new TestRule(evaluate: (c, _) => c.Emit(TestRule.Simple() with { Summary = new string('s', 5000) }));
        var rig = new Rig(new DetectionOptions { MaxTextLength = 100 }, rules: rule);
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        var a = Assert.Single(rig.Engine.GetAlerts());
        Assert.Equal(100, a.Summary.Length);
        Assert.Equal(1, rig.Engine.GetDiagnostics().TextTruncated);
    }

    [Fact]
    public void Findings_beyond_the_per_evaluation_limit_are_counted()
    {
        var rule = new TestRule(evaluate: (c, _) =>
        {
            for (var i = 0; i < 10; i++)
            {
                c.Emit(TestRule.Simple("k" + i));
            }
        });
        var rig = new Rig(new DetectionOptions { MaxFindingsPerRuleEvaluation = 3 }, rules: rule);
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        Assert.Equal(3, rig.Engine.GetAlerts().Count);
        Assert.Equal(7, rig.Engine.GetDiagnostics().FindingsOverPerRuleLimit);
    }

    [Fact]
    public void A_rule_over_its_budget_is_stopped_its_partial_findings_are_discarded_and_other_rules_still_run()
    {
        var greedy = new TestRule("MATTER.EXP.TEST.0001", (c, _) =>
        {
            c.Emit(TestRule.Simple("partial"));
            c.Charge(10_000);
        }, m => m with { Budget = new RuleBudget { MaxWorkUnitsPerEvaluation = 20, MaxStateEntries = 0 } });
        var good = new TestRule("MATTER.EXP.TEST.0002", (c, _) => c.Emit(TestRule.Simple("good")));
        var rig = new Rig(rules: [greedy, good]);
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        Assert.Single(rig.Engine.GetAlerts());
        var s = rig.Engine.GetRuleStatuses();
        Assert.Equal(1, s[0].BudgetExceeded);
        Assert.Equal(nameof(DetectionBudgetExceededException), s[0].LastFault);
        Assert.Equal(0, s[1].BudgetExceeded);
    }

    [Fact]
    public void A_rule_that_keeps_failing_is_quarantined_and_reenabling_restores_it()
    {
        var fail = true;
        var rule = new TestRule(evaluate: (c, _) =>
        {
            if (fail)
            {
                throw new InvalidOperationException("secret path C:\\Users\\someone\\file.exe");
            }

            c.Emit(TestRule.Simple());
        });
        var rig = new Rig(rules: rule);
        var t = new SyntheticTelemetry();
        for (var i = 0; i < 5; i++)
        {
            rig.Feed(t.Start(i + 1, i, null, @"C:\a.exe"));
        }

        var s = Assert.Single(rig.Engine.GetRuleStatuses());
        Assert.True(s.Faulted);
        Assert.Equal(3, s.Faults);
        Assert.Equal(3, s.Evaluations);
        Assert.Equal(nameof(InvalidOperationException), s.LastFault);
        Assert.DoesNotContain("secret", s.LastFault, StringComparison.Ordinal);
        Assert.Equal(1, rig.Engine.GetDiagnostics().RulesQuarantined);

        fail = false;
        rig.Registry.Enable(rule.Manifest.Id);
        rig.Feed(t.Start(9, 9, null, @"C:\a.exe"));
        Assert.Single(rig.Engine.GetAlerts());
        Assert.False(rig.Engine.GetRuleStatuses()[0].Faulted);
    }

    [Fact]
    public void A_success_resets_the_fault_count()
    {
        var n = 0;
        var rule = new TestRule(evaluate: (_, _) =>
        {
            n++;
            if (n % 3 != 0)
            {
                throw new InvalidOperationException();
            }
        });
        var rig = new Rig(rules: rule);
        var t = new SyntheticTelemetry();
        for (var i = 0; i < 12; i++)
        {
            rig.Feed(t.Start(i + 1, i, null, @"C:\a.exe"));
        }

        Assert.False(rig.Engine.GetRuleStatuses()[0].Faulted);
        Assert.Equal(12, rig.Engine.GetRuleStatuses()[0].Evaluations);
    }

    [Fact]
    public void A_consistently_slow_rule_is_quarantined_by_elapsed_time()
    {
        var time = new ManualTime();
        var rule = new TestRule(evaluate: (_, _) => time.Spend(TimeSpan.FromMilliseconds(500)));
        var rig = new Rig(detectionTime: time, rules: rule);
        var t = new SyntheticTelemetry();
        for (var i = 0; i < 5; i++)
        {
            rig.Feed(t.Start(i + 1, i, null, @"C:\a.exe"));
        }

        var s = rig.Engine.GetRuleStatuses()[0];
        Assert.True(s.Faulted);
        Assert.Equal(3, s.SlowEvaluations);
        Assert.Equal(TimeSpan.FromMilliseconds(500), s.MaxElapsed);
    }

    [Fact]
    public void The_per_event_budget_stops_later_rules_instead_of_letting_the_total_grow()
    {
        TestRule Spender(string id) => new(id, (c, _) => c.Charge(300), m => m with { Budget = new RuleBudget { MaxWorkUnitsPerEvaluation = 400, MaxStateEntries = 0 } });
        var rig = new Rig(new DetectionOptions { MaxWorkUnitsPerEvent = 500 }, null, Spender("MATTER.EXP.TEST.0001"), Spender("MATTER.EXP.TEST.0002"), Spender("MATTER.EXP.TEST.0003"));
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        var d = rig.Engine.GetDiagnostics();
        Assert.True(d.WorkUnitsTotal <= 500, $"Spent {d.WorkUnitsTotal}.");
        Assert.True(d.RulesSkippedForEventBudget >= 1);
        // Running out of the shared event budget is not the rule's own fault.
        Assert.All(rig.Engine.GetRuleStatuses(), s => Assert.Equal(0, s.BudgetExceeded));
        Assert.All(rig.Engine.GetRuleStatuses(), s => Assert.False(s.Faulted));
    }

    [Fact]
    public void Rules_run_in_a_fixed_order_regardless_of_registration_order()
    {
        var order = new List<string>();
        TestRule Named(string id) => new(id, (_, _) => order.Add(id));
        var rig = new Rig(rules: [Named("MATTER.EXP.TEST.0003"), Named("MATTER.EXP.TEST.0001"), Named("MATTER.EXP.TEST.0002")]);
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        Assert.Equal(["MATTER.EXP.TEST.0001", "MATTER.EXP.TEST.0002", "MATTER.EXP.TEST.0003"], order);
    }

    [Fact]
    public void Rules_can_read_process_ancestry_and_it_costs_budget()
    {
        int used = 0;
        Matter.ProcessIntelligence.ProcessAncestry? ancestry = null;
        var rule = new TestRule(evaluate: (c, i) =>
        {
            ancestry = c.GetAncestry(i.Event.Subject!);
            used = c.WorkUnitsUsed;
        });
        var rig = new Rig(rules: rule);
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        rig.Feed(t.Start(2, 1, 1, @"C:\b.exe"));
        rig.Feed(t.Start(3, 2, 2, @"C:\c.exe"));
        Assert.Equal(3, ancestry!.Chain.Count);
        Assert.Equal(5, used);
    }

    [Fact]
    public void Evaluation_is_repeatable()
    {
        static string Run()
        {
            var rig = new Rig(rules: [.. Experimental.ExperimentalRules.All]);
            foreach (var rule in Experimental.ExperimentalRules.All)
            {
                foreach (var c in rule.Validation.Cases)
                {
                    rig.Feed(c.Events);
                }
            }

            return string.Join('\n', rig.Engine.GetAlerts().Select(a => $"{a.AlertId}|{a.DedupKey}|{a.Score}|{a.Severity}|{a.Confidence}|{a.Occurrences}|{string.Join(',', a.Evidence.Select(e => e.Code))}|{string.Join(',', a.Provenance.InputEventIds)}"));
        }

        var first = Run();
        Assert.NotEmpty(first);
        Assert.Equal(first, Run());
    }
}
