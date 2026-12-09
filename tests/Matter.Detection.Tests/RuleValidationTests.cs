using System;
using System.IO;
using System.Linq;
using Matter.Detection.Experimental;
using Matter.Detection.Validation;
using Xunit;

namespace Matter.Detection.Tests;

public sealed class RuleValidationTests
{
    public static TheoryData<string> RuleIds => [.. ExperimentalRules.All.Select(r => r.Manifest.Id)];

    private static IDetectionRule Find(string id) => ExperimentalRules.All.Single(r => r.Manifest.Id == id);

    [Theory]
    [MemberData(nameof(RuleIds))]
    public void Every_shipped_rule_passes_its_own_validation_and_the_benign_corpus(string id)
    {
        var report = ValidationRunner.Run(Find(id));
        Assert.True(report.Passed, string.Join(Environment.NewLine, report.Failures));
    }

    [Theory]
    [MemberData(nameof(RuleIds))]
    public void Every_shipped_rule_is_labelled_experimental_everywhere(string id)
    {
        var rule = Find(id);
        var m = rule.Manifest;
        Assert.Equal(RuleMaturity.Experimental, m.Maturity);
        Assert.Contains(".EXP.", m.Id, StringComparison.Ordinal);
        Assert.StartsWith(DetectionText.ExperimentalLabel, m.Title, StringComparison.Ordinal);
        Assert.True(m.MaxConfidence <= DetectionConfidence.Medium);
        Assert.True(m.MaxSeverity <= DetectionSeverity.High);
        Assert.NotEmpty(m.KnownLimitations);
        Assert.All(m.KnownLimitations, l => Assert.False(string.IsNullOrWhiteSpace(l)));
        Assert.False(string.IsNullOrWhiteSpace(m.Rationale));
    }

    [Theory]
    [MemberData(nameof(RuleIds))]
    public void Every_shipped_rule_has_positive_negative_and_regression_cases_with_expected_evidence(string id)
    {
        var pack = Find(id).Validation;
        Assert.Empty(ValidationPackStructure.Check(Find(id).Manifest, pack));
        Assert.Contains(pack.Cases, c => c.Kind == CaseKind.Positive);
        Assert.Contains(pack.Cases, c => c.Kind == CaseKind.Negative);
        Assert.Contains(pack.Cases, c => c.Kind == CaseKind.Regression);
        Assert.All(pack.Cases.Where(c => c.Kind == CaseKind.Positive), c => Assert.All(c.Expected, e => Assert.NotEmpty(e.EvidenceCodes)));
        Assert.All(pack.Cases.Where(c => c.Kind == CaseKind.Regression), c => Assert.False(string.IsNullOrWhiteSpace(c.RegressionReference)));
    }

    [Theory]
    [MemberData(nameof(RuleIds))]
    public void Performance_is_measured_and_within_the_declared_budget(string id)
    {
        var rule = Find(id);
        var p = ValidationRunner.Run(rule).Performance;
        Assert.True(p.Evaluations > 0);
        Assert.True(p.MaxWorkUnitsPerEvaluation > 0);
        Assert.True(p.MaxWorkUnitsPerEvaluation <= rule.Manifest.Budget.MaxWorkUnitsPerEvaluation);
        Assert.True(p.PeakStateEntries <= rule.Manifest.Budget.MaxStateEntries);
        Assert.True(p.MeanMicrosecondsPerEvaluation >= 0);
    }

    [Fact]
    public void Each_rules_declared_false_positives_really_occur_and_undeclared_ones_do_not()
    {
        foreach (var rule in ExperimentalRules.All)
        {
            var r = ValidationRunner.Run(rule);
            foreach (var declared in rule.Validation.KnownFalsePositives)
            {
                Assert.Contains(r.FalsePositives, f => f.Scenario == declared.ScenarioName && f.AlertsRaised > 0);
                Assert.False(string.IsNullOrWhiteSpace(declared.Reason));
            }

            Assert.All(r.FalsePositives.Where(f => rule.Validation.KnownFalsePositives.All(k => k.ScenarioName != f.Scenario)), f => Assert.Equal(0, f.AlertsRaised));
        }
    }

    [Fact]
    public void A_declared_false_positive_that_stops_firing_fails_validation_so_the_declaration_stays_honest()
    {
        var real = new OfficeSpawnsScriptInterpreterRule();
        var stale = new TestRuleWithPack(real, real.Validation with { KnownFalsePositives = [.. real.Validation.KnownFalsePositives, new KnownFalsePositive("interactive-shell-from-explorer", "Wrongly declared.")] });
        var report = ValidationRunner.Run(stale);
        Assert.False(report.Passed);
        Assert.Contains(report.Failures, f => f.Contains("Declared as a known false positive but raised nothing", StringComparison.Ordinal));

        var unknown = new TestRuleWithPack(real, real.Validation with { KnownFalsePositives = [new KnownFalsePositive("no-such-scenario", "x")] });
        Assert.Contains(ValidationRunner.Run(unknown).Failures, f => f.Contains("does not name a corpus scenario", StringComparison.Ordinal));
    }

    [Fact]
    public void An_undeclared_false_positive_fails_validation()
    {
        var real = new OfficeSpawnsScriptInterpreterRule();
        var undeclared = new TestRuleWithPack(real, real.Validation with { KnownFalsePositives = [] });
        var report = ValidationRunner.Run(undeclared);
        Assert.False(report.Passed);
        Assert.Contains(report.Failures, f => f.Contains(ScenarioNames.AdminMacroRunsCScript, StringComparison.Ordinal));
    }

    [Fact]
    public void A_broken_rule_fails_its_positive_cases()
    {
        var real = new OfficeSpawnsScriptInterpreterRule();
        var broken = new TestRuleWithPack(real, real.Validation, evaluate: (_, _) => { });
        var report = ValidationRunner.Run(broken);
        Assert.False(report.Passed);
        Assert.Contains(report.Cases, c => c.Kind == CaseKind.Positive && !c.Passed);
    }

    [Fact]
    public void An_over_eager_rule_fails_its_negative_cases()
    {
        var real = new OfficeSpawnsScriptInterpreterRule();
        var eager = new TestRuleWithPack(real, real.Validation, evaluate: (c, _) => c.Emit(TestRule.Simple("always")));
        var report = ValidationRunner.Run(eager);
        Assert.False(report.Passed);
        Assert.Contains(report.Cases, c => c.Kind == CaseKind.Negative && !c.Passed);
    }

    [Fact]
    public void A_rule_that_faults_during_validation_fails_it()
    {
        var real = new OfficeSpawnsScriptInterpreterRule();
        var faulty = new TestRuleWithPack(real, real.Validation, evaluate: (_, _) => throw new InvalidOperationException());
        Assert.Contains(ValidationRunner.Run(faulty).Failures, f => f.Contains("faulted", StringComparison.Ordinal));
    }

    [Fact]
    public void Wrong_expectations_are_caught_not_ignored()
    {
        var real = new OfficeSpawnsScriptInterpreterRule();
        var positive = real.Validation.Cases.First(c => c.Kind == CaseKind.Positive);
        var wrong = positive with
        {
            Expected = [new ExpectedAlert { EvidenceCodes = ["NOT_THERE"], AbsentEvidenceCodes = ["OFFICE_PARENT"], Severity = DetectionSeverity.Critical, Confidence = DetectionConfidence.High, MinScore = 99, MaxScore = 1, Occurrences = 7 }],
        };
        var pack = real.Validation with { Cases = [wrong, .. real.Validation.Cases.Where(c => c.Kind != CaseKind.Positive)] };
        var failures = ValidationRunner.Run(new TestRuleWithPack(real, pack)).Failures;
        Assert.Contains(failures, f => f.Contains("lacks evidence NOT_THERE", StringComparison.Ordinal));
        Assert.Contains(failures, f => f.Contains("unexpected evidence OFFICE_PARENT", StringComparison.Ordinal));
        Assert.Contains(failures, f => f.Contains("severity", StringComparison.Ordinal));
        Assert.Contains(failures, f => f.Contains("confidence", StringComparison.Ordinal));
        Assert.Contains(failures, f => f.Contains("below 99", StringComparison.Ordinal));
        Assert.Contains(failures, f => f.Contains("above 1", StringComparison.Ordinal));
        Assert.Contains(failures, f => f.Contains("occurrence", StringComparison.Ordinal));
    }

    [Fact]
    public void The_synthetic_builder_is_deterministic_and_always_marked_synthetic()
    {
        var a = new SyntheticTelemetry();
        var b = new SyntheticTelemetry();
        var ea = a.Start(1, 0, null, @"C:\x.exe");
        var eb = b.Start(1, 0, null, @"C:\x.exe");
        Assert.Equal(ea.Event.EventId, eb.Event.EventId);
        Assert.NotEqual(ea.Event.EventId, a.Start(2, 0, null, @"C:\x.exe").Event.EventId);
        Assert.Equal(Matter.Contracts.TelemetrySource.Synthetic, ea.Event.Provenance.Source);
        Assert.Equal(Matter.Contracts.TelemetrySource.Synthetic, a.ServiceInstalled("s", null, 1).Event.Provenance.Source);
        Assert.Equal(Matter.Contracts.TelemetrySource.Synthetic, a.Logon(Matter.Contracts.LogonOutcome.Failed, 3, 2).Event.Provenance.Source);
    }

    [Fact]
    public void Every_shipped_rule_contributes_to_the_corpus_and_the_corpus_has_no_duplicates()
    {
        var names = BenignCorpus.All.Select(s => s.Name).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
        Assert.All(BenignCorpus.All, s => Assert.All(s.Events, e => Assert.Equal(Matter.Contracts.TelemetrySource.Synthetic, e.Event.Provenance.Source)));
        Assert.Equal(ExperimentalRules.All.Count, ExperimentalRules.All.Select(r => r.Manifest.Id).Distinct().Count());
    }

    [Fact]
    public void The_report_renders_and_optionally_writes_the_review_document()
    {
        var items = ExperimentalRules.All.Select(r => (r, ValidationRunner.Run(r))).ToList();
        var md = ValidationReportWriter.ToMarkdown(items);
        Assert.Contains("not been independently validated", md, StringComparison.Ordinal);
        foreach (var r in ExperimentalRules.All)
        {
            Assert.Contains(r.Manifest.Id, md, StringComparison.Ordinal);
        }

        var path = Environment.GetEnvironmentVariable("MATTER_VALIDATION_REPORT_PATH");
        if (!string.IsNullOrEmpty(path))
        {
            File.WriteAllText(path, md);
        }
    }

    /// <summary>Wraps a real rule with a different pack or behaviour, to prove the validation itself catches faults.</summary>
    private sealed class TestRuleWithPack(IDetectionRule inner, RuleValidationPack pack, Action<RuleContext, DetectionInput>? evaluate = null) : DetectionRuleBase
    {
        public override RuleManifest Manifest => inner.Manifest;

        public override RuleValidationPack Validation => pack;

        public override void Evaluate(RuleContext context, DetectionInput input)
        {
            if (evaluate is null)
            {
                inner.Evaluate(context, input);
            }
            else
            {
                evaluate(context, input);
            }
        }
    }
}
