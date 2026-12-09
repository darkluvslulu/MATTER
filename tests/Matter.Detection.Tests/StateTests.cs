using System;
using Matter.Detection.Validation;
using Xunit;

namespace Matter.Detection.Tests;

public sealed class StateTests
{
    private static DateTimeOffset At(double s) => SyntheticTelemetry.At(s);

    private static RuleStateStore Store(int cap = 1000) => new(cap);

    [Fact]
    public void A_counter_counts_events_inside_the_window_only()
    {
        var c = Store().Counter("c", TimeSpan.FromSeconds(60), 10, 100);
        Assert.Equal(1, c.Record("k", At(0)).Count);
        Assert.Equal(2, c.Record("k", At(30)).Count);
        Assert.Equal(3, c.Record("k", At(59)).Count);
        var o = c.Record("k", At(100));
        Assert.Equal(2, o.Count);
        Assert.Equal(At(59), o.Earliest);
        Assert.Equal(At(100), o.Latest);
    }

    [Fact]
    public void Events_exactly_a_window_old_are_outside_it()
    {
        var c = Store().Counter("c", TimeSpan.FromSeconds(60), 10, 100);
        c.Record("k", At(0));
        Assert.Equal(1, c.Record("k", At(60)).Count);
    }

    [Fact]
    public void Slightly_out_of_order_events_count_but_events_older_than_the_window_are_ignored_and_reported()
    {
        var c = Store().Counter("c", TimeSpan.FromSeconds(60), 10, 100);
        c.Record("k", At(50));
        Assert.Equal(2, c.Record("k", At(40)).Count);
        var late = c.Record("k", At(-100));
        Assert.True(late.Ignored);
        Assert.Equal(2, late.Count);
        Assert.Equal(1, c.IgnoredLateEvents);
    }

    [Fact]
    public void Keys_are_independent()
    {
        var c = Store().Counter("c", TimeSpan.FromSeconds(60), 10, 100);
        c.Record("a", At(0));
        c.Record("a", At(1));
        Assert.Equal(1, c.Record("b", At(2)).Count);
    }

    [Fact]
    public void Key_and_per_key_limits_hold_and_the_loss_is_counted()
    {
        var c = Store().Counter("c", TimeSpan.FromDays(1), 3, 5);
        for (var i = 0; i < 10; i++)
        {
            c.Record("a", At(i));
        }

        Assert.Equal(5, c.Record("a", At(10)).Count);
        Assert.Equal(6, c.EventsDroppedAtPerKeyLimit);

        c.Record("b", At(11));
        c.Record("c", At(12));
        c.Record("d", At(13));
        Assert.Equal(3, c.KeyCount);
        Assert.Equal(1, c.KeysEvicted);
        Assert.Equal(1, c.Record("a", At(14)).Count);
    }

    [Fact]
    public void The_least_recently_used_key_is_the_one_forgotten()
    {
        var c = Store().Counter("c", TimeSpan.FromDays(1), 2, 5);
        c.Record("a", At(0));
        c.Record("b", At(1));
        c.Record("a", At(2));
        c.Record("c", At(3));
        Assert.Equal(3, c.Record("a", At(4)).Count);
        Assert.Equal(1, c.Record("b", At(5)).Count);
    }

    [Fact]
    public void A_timed_store_returns_only_values_that_are_earlier_and_fresh()
    {
        var s = Store().Store<string>("s", TimeSpan.FromSeconds(100), 5);
        s.Put("k", At(50), "v");
        Assert.True(s.TryGetEarlier("k", At(60), out var v, out var at));
        Assert.Equal(("v", At(50)), (v, at));
        Assert.False(s.TryGetEarlier("k", At(40), out _, out _));
        Assert.False(s.TryGetEarlier("k", At(151), out _, out _));
        Assert.True(s.TryGetEarlier("k", At(150), out _, out _));
        Assert.False(s.TryGetEarlier("missing", At(60), out _, out _));
    }

    [Fact]
    public void A_timed_store_can_look_forward_for_out_of_order_delivery()
    {
        var s = Store().Store<string>("s", TimeSpan.FromSeconds(100), 5);
        s.Put("k", At(50), "v");
        Assert.True(s.TryGetLater("k", At(0), out _, out _));
        Assert.False(s.TryGetLater("k", At(51), out _, out _));
        Assert.False(s.TryGetLater("k", At(-51), out _, out _));
    }

    [Fact]
    public void A_timed_store_is_bounded()
    {
        var s = Store().Store<int>("s", TimeSpan.FromDays(1), 3);
        for (var i = 0; i < 10; i++)
        {
            s.Put("k" + i, At(i), i);
        }

        Assert.Equal(3, s.KeyCount);
        Assert.Equal(7, s.KeysEvicted);
        Assert.False(s.TryGetEarlier("k0", At(100), out _, out _));
        Assert.True(s.TryGetEarlier("k9", At(100), out _, out _));
    }

    [Fact]
    public void Declared_capacity_is_checked_against_the_rules_budget()
    {
        var store = Store(100);
        store.Counter("a", TimeSpan.FromSeconds(1), 5, 10);
        Assert.Equal(50, store.DeclaredCapacity);
        store.Store<int>("b", TimeSpan.FromSeconds(1), 50);
        Assert.Throws<InvalidOperationException>(() => store.Store<int>("c", TimeSpan.FromSeconds(1), 1));
        Assert.Throws<InvalidOperationException>(() => store.Store<string>("b", TimeSpan.FromSeconds(1), 50));
        Assert.Same(store.Counter("a", TimeSpan.FromSeconds(1), 5, 10), store.Counter("a", TimeSpan.FromSeconds(1), 5, 10));
    }

    [Fact]
    public void A_rule_that_overdeclares_state_is_faulted_not_allowed_to_grow()
    {
        var rule = new TestRule(evaluate: (c, _) => c.State.Counter("big", TimeSpan.FromMinutes(1), 1_000_000, 1_000_000),
            manifest: m => m with { Budget = new RuleBudget { MaxStateEntries = 100 } });
        var rig = new Rig(rules: rule);
        rig.Feed(new SyntheticTelemetry().Start(1, 0, null, @"C:\a.exe"));
        var s = rig.Engine.GetRuleStatuses()[0];
        Assert.Equal(1, s.Faults);
        Assert.Equal(nameof(InvalidOperationException), s.LastFault);
        Assert.Equal(0, s.StateEntries);
    }

    [Fact]
    public void Clearing_state_empties_it()
    {
        var store = Store();
        var c = store.Counter("c", TimeSpan.FromMinutes(1), 5, 5);
        c.Record("k", At(0));
        Assert.Equal(1, store.CurrentEntries);
        store.Clear();
        Assert.Equal(0, store.CurrentEntries);
    }
}
