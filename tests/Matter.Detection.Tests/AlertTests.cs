using System;
using System.Linq;
using Matter.Detection.Validation;
using Xunit;

namespace Matter.Detection.Tests;

public sealed class AlertTests
{
    private static TestRule Always(Func<int, Finding>? make = null)
    {
        var n = 0;
        return new TestRule(evaluate: (c, _) => c.Emit((make ?? (_ => TestRule.Simple("same", 10)))(++n)));
    }

    private static Rig Make(DetectionOptions? options = null, TestRule? rule = null) => new(options, null, rule ?? Always());

    [Fact]
    public void Repeated_findings_inside_the_window_merge_into_one_alert()
    {
        var rig = Make();
        var t = new SyntheticTelemetry();
        var s1 = rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        var s2 = rig.Feed(t.Start(2, 30, null, @"C:\a.exe"));
        Assert.Equal(1, s1.AlertsCreated);
        Assert.Equal(1, s2.AlertsMerged);
        var a = Assert.Single(rig.Engine.GetAlerts());
        Assert.Equal(2, a.Occurrences);
        Assert.Equal(SyntheticTelemetry.At(0), a.FirstSeenUtc);
        Assert.Equal(SyntheticTelemetry.At(30), a.LastSeenUtc);
    }

    [Fact]
    public void A_finding_after_the_window_starts_a_new_alert()
    {
        var rig = Make(new DetectionOptions { DedupWindow = TimeSpan.FromMinutes(10) });
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        rig.Feed(t.Start(2, 601, null, @"C:\a.exe"));
        Assert.Equal(2, rig.Engine.GetAlerts().Count);
    }

    [Fact]
    public void Different_keys_and_different_rules_are_not_merged()
    {
        var a = new TestRule("MATTER.EXP.TEST.0001", (c, i) => c.Emit(TestRule.Simple("k" + i.Event.Subject!.ProcessId)));
        var b = new TestRule("MATTER.EXP.TEST.0002", (c, _) => c.Emit(TestRule.Simple("k1")));
        var rig = new Rig(rules: [a, b]);
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        rig.Feed(t.Start(2, 1, null, @"C:\a.exe"));
        var alerts = rig.Engine.GetAlerts();
        Assert.Equal(3, alerts.Count);
        Assert.Equal(2, alerts.Count(x => x.Provenance.RuleId == "MATTER.EXP.TEST.0001"));
        Assert.Equal(2, Assert.Single(alerts, x => x.Provenance.RuleId == "MATTER.EXP.TEST.0002").Occurrences);
    }

    [Fact]
    public void A_stronger_recurrence_replaces_the_evidence_but_a_weaker_one_does_not()
    {
        var rig = Make(rule: Always(n => TestRule.Simple("same", n == 2 ? 20 : 10, n == 2 ? DetectionSeverity.High : DetectionSeverity.Low)));
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        rig.Feed(t.Start(2, 1, null, @"C:\a.exe"));
        rig.Feed(t.Start(3, 2, null, @"C:\a.exe"));
        var a = Assert.Single(rig.Engine.GetAlerts());
        Assert.Equal(20, a.Score);
        Assert.Equal(DetectionSeverity.High, a.Severity);
        Assert.Equal(3, a.Occurrences);
    }

    [Fact]
    public void Provenance_identifies_rule_engine_and_telemetry_and_is_bounded()
    {
        var rig = Make(new DetectionOptions { MaxProvenanceEvents = 4 });
        var t = new SyntheticTelemetry();
        var events = Enumerable.Range(1, 12).Select(i => t.Start(i, i, null, @"C:\a.exe")).ToList();
        rig.Feed(events);
        var a = Assert.Single(rig.Engine.GetAlerts());
        var p = a.Provenance;
        Assert.Equal("MATTER.EXP.TEST.0001", p.RuleId);
        Assert.Equal(new Version(1, 0, 0), p.RuleVersion);
        Assert.Equal(64, p.RuleFingerprint.Length);
        Assert.Equal(RuleMaturity.Experimental, p.RuleMaturity);
        Assert.Equal(DetectionMethod.DeterministicRule, p.Method);
        Assert.Equal(DetectionEngine.EngineVersion, p.EngineVersion);
        Assert.Equal(DetectionEngine.ApiVersion, p.EngineApiVersion);
        Assert.True(p.IncludesSyntheticTelemetry);
        Assert.Equal(4, p.InputEventIds.Count);
        Assert.Equal(events[0].Event.EventId, p.InputEventIds[0]);
        Assert.Equal(events[^1].Event.EventId, p.InputEventIds[^1]);
        var c = Assert.Single(p.Collectors);
        Assert.Equal("matter.synthetic", c.CollectorId);
    }

    [Fact]
    public void The_fingerprint_changes_when_the_rules_contract_changes()
    {
        var a = new TestRule().Manifest;
        Assert.Equal(a.Fingerprint(), new TestRule().Manifest.Fingerprint());
        Assert.NotEqual(a.Fingerprint(), (a with { Version = new Version(1, 0, 1) }).Fingerprint());
        Assert.NotEqual(a.Fingerprint(), (a with { KnownLimitations = ["Different."] }).Fingerprint());
        Assert.NotEqual(a.Fingerprint(), (a with { MaxSeverity = DetectionSeverity.Low }).Fingerprint());
    }

    [Fact]
    public void Every_alert_states_that_it_is_not_proof_of_compromise()
    {
        Assert.Contains("not proof of compromise", Alert.Interpretation, StringComparison.Ordinal);
        Assert.Contains("no action", Alert.Interpretation, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Returned_alerts_are_snapshots_that_later_activity_does_not_change()
    {
        var rig = Make();
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        var before = Assert.Single(rig.Engine.GetAlerts());
        rig.Feed(t.Start(2, 1, null, @"C:\a.exe"));
        rig.Engine.Transition(before.AlertId, AlertState.Acknowledged, "analyst");
        Assert.Equal(1, before.Occurrences);
        Assert.Equal(AlertState.Open, before.State);
        Assert.Empty(before.History);
        Assert.Equal(2, rig.Engine.GetAlert(before.AlertId)!.Occurrences);
    }

    [Fact]
    public void The_lifecycle_allows_review_and_records_who_did_what()
    {
        var time = new ManualTime();
        time.SetNow(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero));
        var rig = new Rig(null, time, Always());
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        var id = rig.Engine.GetAlerts()[0].AlertId;

        Assert.Equal(TransitionOutcome.Applied, rig.Engine.Transition(id, AlertState.Acknowledged, "analyst-1", "looking"));
        Assert.Equal(TransitionOutcome.Applied, rig.Engine.Transition(id, AlertState.Resolved, "analyst-1", "benign installer"));
        var a = rig.Engine.GetAlert(id)!;
        Assert.Equal(AlertState.Resolved, a.State);
        Assert.Equal(2, a.History.Count);
        Assert.Equal(("analyst-1", AlertState.Open, AlertState.Acknowledged), (a.History[0].Actor, a.History[0].From, a.History[0].To));
        Assert.Equal(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), a.History[0].AtUtc);

        Assert.Equal(TransitionOutcome.Applied, rig.Engine.Transition(id, AlertState.Open, "analyst-2", "reopened"));
        Assert.Equal(AlertState.Open, rig.Engine.GetAlert(id)!.State);
    }

    [Theory]
    [InlineData(AlertState.Open, AlertState.Open)]
    [InlineData(AlertState.Open, AlertState.Expired)]
    public void Disallowed_transitions_are_refused(AlertState from, AlertState to)
    {
        var rig = Make();
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        var id = rig.Engine.GetAlerts()[0].AlertId;
        Assert.Equal(from, rig.Engine.GetAlert(id)!.State);
        Assert.Equal(TransitionOutcome.NotAllowed, rig.Engine.Transition(id, to, "analyst"));
    }

    [Fact]
    public void Transition_inputs_are_validated()
    {
        var rig = Make(new DetectionOptions { MaxTextLength = 20 });
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        var id = rig.Engine.GetAlerts()[0].AlertId;
        Assert.Equal(TransitionOutcome.NotFound, rig.Engine.Transition("ALERT-99999999", AlertState.Resolved, "a"));
        Assert.Equal(TransitionOutcome.InvalidActor, rig.Engine.Transition(id, AlertState.Resolved, " "));
        Assert.Equal(TransitionOutcome.InvalidActor, rig.Engine.Transition(id, AlertState.Resolved, new string('x', 129)));
        Assert.Equal(TransitionOutcome.NoteTooLong, rig.Engine.Transition(id, AlertState.Resolved, "a", new string('n', 21)));
        Assert.Equal(TransitionOutcome.ReasonRequired, rig.Engine.Transition(id, AlertState.Dismissed, "a"));
        Assert.Equal(AlertState.Open, rig.Engine.GetAlert(id)!.State);
    }

    [Fact]
    public void A_dismissed_alert_counts_recurrences_without_raising_again()
    {
        var rig = Make();
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        var id = rig.Engine.GetAlerts()[0].AlertId;
        Assert.Equal(TransitionOutcome.Applied, rig.Engine.Transition(id, AlertState.Dismissed, "analyst", "known tool", DismissReason.ExpectedBehaviour));
        var s = rig.Feed(t.Start(2, 10, null, @"C:\a.exe"));
        Assert.Equal(1, s.AlertsSuppressed);
        var a = Assert.Single(rig.Engine.GetAlerts());
        Assert.Equal(AlertState.Dismissed, a.State);
        Assert.Equal(DismissReason.ExpectedBehaviour, a.DismissReason);
        Assert.Equal(1, a.SuppressedOccurrences);
        Assert.Equal(1, a.Occurrences);
        Assert.Equal(1, rig.Engine.GetDiagnostics().AlertsSuppressed);

        Assert.Equal(TransitionOutcome.Applied, rig.Engine.Transition(id, AlertState.Open, "analyst"));
        Assert.Null(rig.Engine.GetAlert(id)!.DismissReason);
    }

    [Fact]
    public void A_recurrence_after_resolution_raises_a_new_alert()
    {
        var rig = Make();
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        rig.Engine.Transition(rig.Engine.GetAlerts()[0].AlertId, AlertState.Resolved, "analyst");
        rig.Feed(t.Start(2, 10, null, @"C:\a.exe"));
        Assert.Equal(2, rig.Engine.GetAlerts().Count);
    }

    [Fact]
    public void Stale_alerts_expire_and_expired_alerts_cannot_be_changed_by_a_person()
    {
        var rig = Make(new DetectionOptions { AlertLifetime = TimeSpan.FromHours(2), TerminalRetention = TimeSpan.FromHours(5) });
        var t = new SyntheticTelemetry();
        rig.Feed(t.Start(1, 0, null, @"C:\a.exe"));
        var id = rig.Engine.GetAlerts()[0].AlertId;
        rig.Feed(t.ServiceInstalled("s", null, 3 * 3600));
        var a = rig.Engine.GetAlert(id)!;
        Assert.Equal(AlertState.Expired, a.State);
        Assert.Equal("engine", a.History[^1].Actor);
        Assert.Equal(TransitionOutcome.NotAllowed, rig.Engine.Transition(id, AlertState.Open, "analyst"));
        Assert.Equal(1, rig.Engine.GetDiagnostics().AlertsExpired);

        rig.Feed(t.ServiceInstalled("s", null, 9 * 3600));
        Assert.Null(rig.Engine.GetAlert(id));
        Assert.Equal(1, rig.Engine.GetDiagnostics().ClosedAlertsRemoved);
    }

    [Fact]
    public void The_alert_store_is_bounded_closed_alerts_go_first_and_overflow_is_counted()
    {
        var rig = Make(new DetectionOptions { MaxAlerts = 3 }, new TestRule(evaluate: (c, i) => c.Emit(TestRule.Simple("k" + i.Event.Subject!.ProcessId))));
        var t = new SyntheticTelemetry();
        for (var i = 1; i <= 3; i++)
        {
            rig.Feed(t.Start(i, i, null, @"C:\a.exe"));
        }

        var first = rig.Engine.GetAlerts()[0].AlertId;
        rig.Engine.Transition(first, AlertState.Resolved, "analyst");
        var s = rig.Feed(t.Start(4, 4, null, @"C:\a.exe"));
        Assert.Equal(1, s.AlertsCreated);
        Assert.Null(rig.Engine.GetAlert(first));
        Assert.Equal(3, rig.Engine.GetAlerts().Count);
        Assert.Equal(1, rig.Engine.GetDiagnostics().ClosedAlertsEvicted);

        var dropped = rig.Feed(t.Start(5, 5, null, @"C:\a.exe"));
        Assert.Equal(1, dropped.AlertsDropped);
        Assert.Equal(3, rig.Engine.GetAlerts().Count);
        Assert.Equal(1, rig.Engine.GetDiagnostics().AlertsDropped);
    }

    [Fact]
    public void Alert_history_is_bounded()
    {
        var rig = Make(new DetectionOptions { MaxHistoryPerAlert = 4 });
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        var id = rig.Engine.GetAlerts()[0].AlertId;
        var outcomes = new System.Collections.Generic.List<TransitionOutcome>();
        for (var i = 0; i < 6; i++)
        {
            outcomes.Add(rig.Engine.Transition(id, rig.Engine.GetAlert(id)!.State == AlertState.Open ? AlertState.Resolved : AlertState.Open, "a"));
        }

        Assert.Equal(4, outcomes.Count(o => o == TransitionOutcome.Applied));
        Assert.Equal(2, outcomes.Count(o => o == TransitionOutcome.HistoryFull));
        Assert.Equal(4, rig.Engine.GetAlert(id)!.History.Count);
    }

    [Fact]
    public void Listing_filters_by_state_and_rule()
    {
        var a = new TestRule("MATTER.EXP.TEST.0001", (c, _) => c.Emit(TestRule.Simple("a")));
        var b = new TestRule("MATTER.EXP.TEST.0002", (c, _) => c.Emit(TestRule.Simple("b")));
        var rig = new Rig(rules: [a, b]);
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        rig.Engine.Transition(rig.Engine.GetAlerts(ruleId: "MATTER.EXP.TEST.0002")[0].AlertId, AlertState.Resolved, "x");
        Assert.Single(rig.Engine.GetAlerts(AlertState.Open));
        Assert.Single(rig.Engine.GetAlerts(AlertState.Resolved));
        Assert.Single(rig.Engine.GetAlerts(ruleId: "MATTER.EXP.TEST.0001"));
        Assert.Equal(2, rig.Engine.GetAlerts().Count);
    }
}
