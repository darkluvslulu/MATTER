using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Detection.Experimental;
using Matter.Detection.Validation;
using Xunit;

namespace Matter.Detection.Tests;

public sealed class ScaleTests
{
    private static Rig FullRig(DetectionOptions? options = null) => new(options, null, [.. ExperimentalRules.All]);

    private static IEnumerable<ProcessedTelemetry> Noise(int count, SyntheticTelemetry t)
    {
        for (var i = 0; i < count; i++)
        {
            var pid = 1000 + (i % 5000);
            yield return t.Start(pid, 0, null, i % 7 == 0 ? @"C:\Users\u\AppData\Local\Temp\x" + (i % 40) + ".exe" : @"C:\Windows\System32\svchost.exe");
        }
    }

    [Fact]
    public void Fifty_thousand_events_keep_alerts_and_state_inside_their_declared_bounds()
    {
        var options = new DetectionOptions { MaxAlerts = 200 };
        var rig = FullRig(options);
        var t = new SyntheticTelemetry();
        foreach (var e in Noise(50_000, t))
        {
            rig.Feed(e);
        }

        var d = rig.Engine.GetDiagnostics();
        Assert.Equal(50_000, d.EventsReceived);
        Assert.True(d.AlertsHeld <= options.MaxAlerts);
        foreach (var s in rig.Engine.GetRuleStatuses())
        {
            var rule = ExperimentalRules.All.Single(r => r.Manifest.Id == s.RuleId);
            Assert.True(s.StateEntries <= rule.Manifest.Budget.MaxStateEntries, s.RuleId);
            Assert.True(s.MaxWorkUnitsObserved <= rule.Manifest.Budget.MaxWorkUnitsPerEvaluation, s.RuleId);
            Assert.False(s.Faulted);
        }
    }

    [Fact]
    public void Work_units_are_deterministic_for_identical_input()
    {
        static long Run()
        {
            var rig = FullRig();
            foreach (var e in Noise(5_000, new SyntheticTelemetry()))
            {
                rig.Feed(e);
            }

            return rig.Engine.GetDiagnostics().WorkUnitsTotal;
        }

        Assert.Equal(Run(), Run());
    }

    [Fact]
    public async Task Concurrent_evaluation_with_rules_toggled_neither_throws_nor_loses_events()
    {
        var rig = FullRig();
        var t = new SyntheticTelemetry();
        var events = Noise(8_000, t).ToList();
        foreach (var e in events)
        {
            rig.Clock.Observe(e.Event.SourceTimeUtc);
            rig.Processes.Apply(e);
        }

        using var stop = new System.Threading.CancellationTokenSource();
        var toggler = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                foreach (var r in ExperimentalRules.All)
                {
                    rig.Registry.Disable(r.Manifest.Id);
                    rig.Registry.Enable(r.Manifest.Id);
                }
            }
        }, TestContext.Current.CancellationToken);
        var workers = Enumerable.Range(0, 4).Select(w => Task.Run(() =>
        {
            for (var i = w; i < events.Count; i += 4)
            {
                rig.Engine.Evaluate(events[i]);
            }
        }, TestContext.Current.CancellationToken)).ToArray();
        await Task.WhenAll(workers);
        await stop.CancelAsync();
        await toggler;

        Assert.Equal(events.Count, rig.Engine.GetDiagnostics().EventsReceived);
        Assert.All(rig.Engine.GetRuleStatuses(), s => Assert.False(s.Faulted));
    }
}
