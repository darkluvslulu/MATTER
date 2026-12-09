using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Diagnostics;
using Xunit;

namespace Matter.Diagnostics.Tests;

public class HealthAggregatorTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(200);

    private sealed class Check(string component, Func<CancellationToken, ValueTask<HealthReport>> run) : IHealthCheck
    {
        public string Component => component;

        public ValueTask<HealthReport> CheckAsync(CancellationToken cancellationToken) => run(cancellationToken);
    }

    private static HealthReport Report(string component, HealthState state) => new()
    {
        Component = component,
        State = state,
        Reason = state == HealthState.Healthy ? null : "test reason",
        ObservedAtUtc = DateTimeOffset.UtcNow,
    };

    private static Check Returning(string name, HealthState state) =>
        new(name, _ => ValueTask.FromResult(Report(name, state)));

    private static HealthAggregator Make() => new(TimeProvider.System, Timeout);

    [Fact]
    public async Task NoChecks_IsUnknown_NotHealthy()
    {
        var summary = await Make().RunAsync([], TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Unknown, summary.Overall);
    }

    [Fact]
    public async Task AllHealthy_IsHealthy()
    {
        var summary = await Make().RunAsync([Returning("a", HealthState.Healthy), Returning("b", HealthState.Healthy)], TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Healthy, summary.Overall);
        Assert.Equal(2, summary.Reports.Count);
    }

    [Theory]
    [InlineData(HealthState.Unknown, HealthState.Healthy, HealthState.Unknown)]
    [InlineData(HealthState.Degraded, HealthState.Unknown, HealthState.Degraded)]
    [InlineData(HealthState.Unhealthy, HealthState.Degraded, HealthState.Unhealthy)]
    [InlineData(HealthState.Healthy, HealthState.Unhealthy, HealthState.Unhealthy)]
    public async Task Overall_IsMostSevere(HealthState first, HealthState second, HealthState expected)
    {
        var summary = await Make().RunAsync([Returning("a", first), Returning("b", second)], TestContext.Current.CancellationToken);
        Assert.Equal(expected, summary.Overall);
    }

    [Fact]
    public async Task ThrowingCheck_IsUnhealthy_AndDoesNotLeakMessage()
    {
        var bad = new Check("sensor", _ => throw new InvalidOperationException("secret path C:\\private"));
        var summary = await Make().RunAsync([bad, Returning("ok", HealthState.Healthy)], TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Unhealthy, summary.Overall);
        var r = Assert.Single(summary.Reports, x => x.Component == "sensor");
        Assert.Contains("InvalidOperationException", r.Reason);
        Assert.DoesNotContain("private", r.Reason);
    }

    [Fact]
    public async Task HangingCheck_TimesOut_AsUnhealthy()
    {
        var hang = new Check("slow", async ct =>
        {
            await Task.Delay(Timeout.Add(TimeSpan.FromMinutes(5)), ct);
            return Report("slow", HealthState.Healthy);
        });
        var summary = await Make().RunAsync([hang], TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Unhealthy, summary.Overall);
        Assert.Contains("timed out", summary.Reports[0].Reason);
    }

    [Fact]
    public async Task CallerCancellation_Propagates_NotReportedAsHealth()
    {
        using var cts = new CancellationTokenSource();
        var hang = new Check("slow", async ct =>
        {
            await Task.Delay(TimeSpan.FromMinutes(5), ct);
            return Report("slow", HealthState.Healthy);
        });
        var aggregator = new HealthAggregator(TimeProvider.System, TimeSpan.FromMinutes(10));
        var run = aggregator.RunAsync([hang], cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
    }

    [Fact]
    public async Task MalformedReport_IsUnhealthy()
    {
        var malformed = new Check("x", _ => ValueTask.FromResult(Report("x", HealthState.Degraded) with { Reason = null }));
        var summary = await Make().RunAsync([malformed], TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Unhealthy, summary.Overall);
    }

    [Fact]
    public async Task NullReport_IsUnhealthy()
    {
        var nulls = new Check("x", _ => ValueTask.FromResult<HealthReport>(null!));
        var summary = await Make().RunAsync([nulls], TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Unhealthy, summary.Overall);
    }

    [Fact]
    public async Task MislabelledReport_IsUnhealthy()
    {
        var liar = new Check("real_name", _ => ValueTask.FromResult(Report("other_name", HealthState.Healthy)));
        var summary = await Make().RunAsync([liar], TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Unhealthy, summary.Overall);
        Assert.Equal("real_name", summary.Reports[0].Component);
    }

    [Fact]
    public async Task UndefinedState_CountsAsMostSevere()
    {
        // Validator rejects undefined states, so the report is replaced by Unhealthy.
        var weird = new Check("x", _ => ValueTask.FromResult(Report("x", (HealthState)99)));
        var summary = await Make().RunAsync([weird], TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Unhealthy, summary.Overall);
    }

    [Fact]
    public void Constructor_RejectsBadArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new HealthAggregator(null!, Timeout));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HealthAggregator(TimeProvider.System, TimeSpan.Zero));
    }

    [Fact]
    public async Task ChecksRunConcurrently_SoOneSlowCheckDoesNotSerialiseOthers()
    {
        var gate = new TaskCompletionSource();
        var a = new Check("a", async _ => { await gate.Task; return Report("a", HealthState.Healthy); });
        var b = new Check("b", _ => { gate.SetResult(); return ValueTask.FromResult(Report("b", HealthState.Healthy)); });
        var summary = await new HealthAggregator(TimeProvider.System, TimeSpan.FromSeconds(30)).RunAsync([a, b], TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Healthy, summary.Overall);
    }

    [Fact]
    public async Task NullCheckEntry_IsUnhealthy()
    {
        var summary = await Make().RunAsync(new List<IHealthCheck> { null! }, TestContext.Current.CancellationToken);
        Assert.Equal(HealthState.Unhealthy, summary.Overall);
    }
}
