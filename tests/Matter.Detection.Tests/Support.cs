using System;
using System.Collections.Generic;
using Matter.Contracts;
using Matter.Detection.Validation;
using Matter.ProcessIntelligence;

namespace Matter.Detection.Tests;

internal sealed class ManualTime : TimeProvider
{
    private long _ticks;
    private DateTimeOffset _now = SyntheticTelemetry.Origin;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _ticks;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Spend(TimeSpan elapsed) => _ticks += elapsed.Ticks;

    public void SetNow(DateTimeOffset now) => _now = now;
}

internal sealed class EventClock : TimeProvider
{
    private DateTimeOffset _now = DateTimeOffset.UnixEpoch;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Observe(DateTimeOffset t)
    {
        if (t > _now)
        {
            _now = t;
        }
    }
}

/// <summary>A rule built from delegates so tests can make it misbehave in exactly one way.</summary>
internal sealed class TestRule : DetectionRuleBase
{
    private readonly Action<RuleContext, DetectionInput> _evaluate;

    public TestRule(string id = "MATTER.EXP.TEST.0001", Action<RuleContext, DetectionInput>? evaluate = null, Func<RuleManifest, RuleManifest>? manifest = null, RuleValidationPack? pack = null)
    {
        _evaluate = evaluate ?? ((_, _) => { });
        var m = new RuleManifest
        {
            Id = id,
            Version = new Version(1, 0, 0),
            Title = $"{DetectionText.ExperimentalLabel} Test rule",
            Description = "Test.",
            Rationale = "Test.",
            Author = "tests",
            Inputs = [DetectionInputKind.ProcessStarted, DetectionInputKind.ServiceInstalled],
            MaxSeverity = DetectionSeverity.High,
            MaxConfidence = DetectionConfidence.Medium,
            KnownLimitations = ["Test only."],
        };
        Manifest = manifest?.Invoke(m) ?? m;
        Validation = pack ?? MinimalPack();
    }

    public override RuleManifest Manifest { get; }

    public override RuleValidationPack Validation { get; }

    public override void Evaluate(RuleContext context, DetectionInput input) => _evaluate(context, input);

    public static RuleValidationPack MinimalPack()
    {
        var t = new SyntheticTelemetry();
        return new RuleValidationPack
        {
            Cases =
            [
                new DetectionCase { Name = "p", Kind = CaseKind.Positive, Description = "p", Events = [t.Start(1, 0, null, @"C:\a.exe")], Expected = [new ExpectedAlert { EvidenceCodes = ["X"] }] },
                new DetectionCase { Name = "n", Kind = CaseKind.Negative, Description = "n", Events = [t.Start(2, 0, null, @"C:\b.exe")] },
                new DetectionCase { Name = "r", Kind = CaseKind.Regression, Description = "r", Events = [t.Start(3, 0, null, @"C:\c.exe")], RegressionReference = "test" },
            ],
        };
    }

    public static Finding Simple(string key = "k", int points = 10, DetectionSeverity severity = DetectionSeverity.Medium, DetectionConfidence confidence = DetectionConfidence.Low) => new()
    {
        DedupKey = key,
        Summary = "test finding",
        Severity = severity,
        Confidence = confidence,
        Evidence = [new EvidenceItem { Code = "X", Description = "x", Points = points }],
    };
}

/// <summary>A process intelligence engine, a registry and a detection engine wired together the way the sink wires them.</summary>
internal sealed class Rig
{
    public Rig(DetectionOptions? options = null, TimeProvider? detectionTime = null, params IDetectionRule[] rules)
    {
        Clock = new EventClock();
        Processes = new ProcessIntelligenceEngine(time: Clock);
        Registry = new RuleRegistry(new RegistryOptions { ValidateOnRegister = false });
        foreach (var r in rules)
        {
            var result = Registry.Register(r);
            if (!result.Accepted)
            {
                throw new InvalidOperationException(r.Manifest.Id + ": " + string.Join("; ", result.Issues));
            }

            Registry.Enable(r.Manifest.Id);
        }

        Engine = new DetectionEngine(Registry, new ProcessEngineContextSource(Processes), options, detectionTime);
    }

    public EventClock Clock { get; }

    public ProcessIntelligenceEngine Processes { get; }

    public RuleRegistry Registry { get; }

    public DetectionEngine Engine { get; }

    public EvaluationSummary Feed(ProcessedTelemetry item)
    {
        Clock.Observe(item.Event.SourceTimeUtc);
        Processes.Apply(item);
        return Engine.Evaluate(item);
    }

    public void Feed(IEnumerable<ProcessedTelemetry> items)
    {
        foreach (var i in items)
        {
            Feed(i);
        }
    }
}
