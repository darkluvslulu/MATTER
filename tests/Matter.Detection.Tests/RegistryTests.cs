using System;
using System.Linq;
using Matter.Detection.Experimental;
using Matter.Detection.Validation;
using Xunit;

namespace Matter.Detection.Tests;

public sealed class RegistryTests
{
    private static RuleRegistry Lenient() => new(new RegistryOptions { ValidateOnRegister = false });

    private static CompatibilityIssueCode[] Codes(RegistrationResult r) => [.. r.Issues.Select(i => i.Code)];

    [Fact]
    public void A_wellformed_rule_is_accepted_and_starts_disabled()
    {
        var registry = Lenient();
        Assert.True(registry.Register(new TestRule()).Accepted);
        var entry = Assert.Single(registry.List());
        Assert.False(entry.Enabled);
    }

    [Theory]
    [InlineData("matter.exp.test.0001")]
    [InlineData("MATTER.EXP.TEST.1")]
    [InlineData("OTHER.EXP.TEST.0001")]
    [InlineData("")]
    public void Malformed_ids_are_refused(string id)
    {
        var result = Lenient().Register(new TestRule(id));
        Assert.False(result.Accepted);
        Assert.Contains(CompatibilityIssueCode.InvalidId, Codes(result));
    }

    [Fact]
    public void An_experimental_rule_without_the_label_or_exp_segment_is_refused()
    {
        var noLabel = Lenient().Register(new TestRule(manifest: m => m with { Title = "Plain title" }));
        Assert.Contains(CompatibilityIssueCode.ExperimentalNotLabelled, Codes(noLabel));
        var noSegment = Lenient().Register(new TestRule("MATTER.STD.TEST.0001"));
        Assert.Contains(CompatibilityIssueCode.ExperimentalNotLabelled, Codes(noSegment));
    }

    [Fact]
    public void A_rule_claiming_independent_validation_is_refused_because_no_such_process_exists()
    {
        var result = Lenient().Register(new TestRule("MATTER.STD.TEST.0001", manifest: m => m with { Maturity = RuleMaturity.IndependentlyValidated, Title = "Validated" }));
        Assert.Contains(CompatibilityIssueCode.MaturityNotPermitted, Codes(result));
    }

    [Fact]
    public void Experimental_rules_may_not_claim_critical_severity_or_high_confidence()
    {
        Assert.Contains(CompatibilityIssueCode.LimitsTooHighForExperimental, Codes(Lenient().Register(new TestRule(manifest: m => m with { MaxSeverity = DetectionSeverity.Critical }))));
        Assert.Contains(CompatibilityIssueCode.LimitsTooHighForExperimental, Codes(Lenient().Register(new TestRule(manifest: m => m with { MaxConfidence = DetectionConfidence.High }))));
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(0, 0)]
    public void A_rule_for_a_different_engine_api_is_refused(int min, int max)
    {
        var result = Lenient().Register(new TestRule(manifest: m => m with { MinEngineApi = min, MaxEngineApi = max }));
        Assert.Contains(CompatibilityIssueCode.EngineApiOutOfRange, Codes(result));
    }

    [Fact]
    public void Rules_with_no_inputs_or_unknown_inputs_are_refused()
    {
        Assert.Contains(CompatibilityIssueCode.NoInputs, Codes(Lenient().Register(new TestRule(manifest: m => m with { Inputs = [] }))));
        Assert.Contains(CompatibilityIssueCode.UnsupportedInput, Codes(Lenient().Register(new TestRule(manifest: m => m with { Inputs = [(DetectionInputKind)99] }))));
    }

    [Fact]
    public void Missing_documentation_is_refused()
    {
        Assert.Contains(CompatibilityIssueCode.MissingDocumentation, Codes(Lenient().Register(new TestRule(manifest: m => m with { Rationale = " " }))));
    }

    [Theory]
    [InlineData(0, 10, 50)]
    [InlineData(DetectionOptions.HardMaxRuleWorkUnits + 1, 10, 50)]
    [InlineData(10, -1, 50)]
    [InlineData(10, DetectionOptions.HardMaxRuleStateEntries + 1, 50)]
    [InlineData(10, 10, 0)]
    [InlineData(10, 10, 5000)]
    public void Budgets_outside_the_hard_limits_are_refused(int units, int entries, int millis)
    {
        var budget = new RuleBudget { MaxWorkUnitsPerEvaluation = units, MaxStateEntries = entries, MaxElapsedPerEvaluation = TimeSpan.FromMilliseconds(millis) };
        Assert.Contains(CompatibilityIssueCode.InvalidBudget, Codes(Lenient().Register(new TestRule(manifest: m => m with { Budget = budget }))));
    }

    [Fact]
    public void A_version_without_a_build_part_is_refused()
    {
        Assert.Contains(CompatibilityIssueCode.InvalidVersion, Codes(Lenient().Register(new TestRule(manifest: m => m with { Version = new Version(1, 0) }))));
    }

    [Fact]
    public void The_same_id_and_version_cannot_be_registered_twice_but_a_new_version_can()
    {
        var registry = Lenient();
        Assert.True(registry.Register(new TestRule()).Accepted);
        Assert.Contains(CompatibilityIssueCode.DuplicateVersion, Codes(registry.Register(new TestRule())));
        Assert.True(registry.Register(new TestRule(manifest: m => m with { Version = new Version(1, 1, 0) })).Accepted);
        Assert.Equal(2, registry.List().Count);
    }

    [Fact]
    public void Missing_known_limitations_are_refused()
    {
        var result = Lenient().Register(new TestRule(manifest: m => m with { KnownLimitations = [] }));
        Assert.Contains(result.Issues, i => i.Code == CompatibilityIssueCode.ValidationPackIncomplete && i.Detail.Contains("limitations", StringComparison.Ordinal));
    }

    [Fact]
    public void A_rule_without_a_complete_validation_pack_is_refused()
    {
        var t = new SyntheticTelemetry();
        var positiveOnly = new RuleValidationPack
        {
            Cases = [new DetectionCase { Name = "p", Kind = CaseKind.Positive, Description = "p", Events = [t.Start(1, 0, null, @"C:\a.exe")], Expected = [new ExpectedAlert { EvidenceCodes = ["X"] }] }],
        };
        var result = Lenient().Register(new TestRule(pack: positiveOnly));
        Assert.Contains(result.Issues, i => i.Detail.Contains("No negative case", StringComparison.Ordinal));
        Assert.Contains(result.Issues, i => i.Detail.Contains("No regression case", StringComparison.Ordinal));

        var empty = Lenient().Register(new TestRule(pack: new RuleValidationPack { Cases = [] }));
        Assert.Contains(empty.Issues, i => i.Detail.Contains("No validation cases", StringComparison.Ordinal));
    }

    [Fact]
    public void Pack_cases_must_state_expectations_and_use_synthetic_telemetry()
    {
        var t = new SyntheticTelemetry();
        var bad = new RuleValidationPack
        {
            Cases =
            [
                new DetectionCase { Name = "p", Kind = CaseKind.Positive, Description = "p", Events = [t.Start(1, 0, null, @"C:\a.exe")] },
                new DetectionCase { Name = "n", Kind = CaseKind.Negative, Description = "n", Events = [t.Start(2, 0, null, @"C:\b.exe")], Expected = [new ExpectedAlert { EvidenceCodes = ["X"] }] },
                new DetectionCase { Name = "r", Kind = CaseKind.Regression, Description = "r", Events = [t.Start(3, 0, null, @"C:\c.exe")] },
                new DetectionCase { Name = "q", Kind = CaseKind.Positive, Description = "q", Events = [t.Start(4, 0, null, @"C:\d.exe")], Expected = [new ExpectedAlert { EvidenceCodes = [] }] },
            ],
        };
        var issues = ValidationPackStructure.Check(new TestRule().Manifest, bad);
        Assert.Contains(issues, i => i.Contains("Positive case 'p' expects no alert", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("Negative case 'n' expects an alert", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("Regression case 'r'", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("without expected evidence", StringComparison.Ordinal));

        var real = t.Start(9, 0, null, @"C:\z.exe");
        var notSynthetic = real with { Event = real.Event with { Provenance = real.Event.Provenance with { Source = Matter.Contracts.TelemetrySource.ProcessSnapshot } } };
        var pack = new RuleValidationPack { Cases = [new DetectionCase { Name = "x", Kind = CaseKind.Negative, Description = "x", Events = [notSynthetic] }] };
        Assert.Contains(ValidationPackStructure.Check(new TestRule().Manifest, pack), i => i.Contains("not marked synthetic", StringComparison.Ordinal));
    }

    [Fact]
    public void A_rule_whose_validation_fails_is_refused_at_registration()
    {
        var registry = new RuleRegistry();
        var result = registry.Register(new TestRule());
        Assert.False(result.Accepted);
        Assert.Contains(CompatibilityIssueCode.ValidationFailed, Codes(result));
        Assert.Empty(registry.List());
    }

    [Fact]
    public void The_shipped_experimental_rules_pass_validation_at_registration()
    {
        var registry = new RuleRegistry();
        foreach (var rule in ExperimentalRules.All)
        {
            var result = registry.Register(rule);
            Assert.True(result.Accepted, string.Join("; ", result.Issues.Select(i => i.Detail)));
        }

        Assert.Equal(ExperimentalRules.All.Count, registry.List().Count);
        Assert.All(registry.List(), e => Assert.False(e.Enabled));
    }

    [Fact]
    public void Enable_and_disable_work_by_id_and_version()
    {
        var registry = Lenient();
        registry.Register(new TestRule());
        registry.Register(new TestRule(manifest: m => m with { Version = new Version(1, 1, 0) }));

        Assert.Equal(EnableOutcome.NotFound, registry.Enable("MATTER.EXP.NOPE.0001"));
        Assert.Equal(EnableOutcome.VersionNotFound, registry.Enable("MATTER.EXP.TEST.0001", new Version(9, 9, 9)));

        Assert.Equal(EnableOutcome.Enabled, registry.Enable("MATTER.EXP.TEST.0001"));
        Assert.Equal(new Version(1, 1, 0), Assert.Single(registry.List(), e => e.Enabled).Manifest.Version);

        Assert.Equal(EnableOutcome.Enabled, registry.Enable("MATTER.EXP.TEST.0001", new Version(1, 0, 0)));
        Assert.Equal(new Version(1, 0, 0), Assert.Single(registry.List(), e => e.Enabled).Manifest.Version);

        Assert.True(registry.Disable("MATTER.EXP.TEST.0001"));
        Assert.DoesNotContain(registry.List(), e => e.Enabled);
        Assert.False(registry.Disable("MATTER.EXP.NOPE.0001"));
    }
}
