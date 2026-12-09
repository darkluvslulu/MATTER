using System;
using System.Collections.Generic;
using Matter.Contracts;
using Xunit;

namespace Matter.Contracts.Tests;

public class HealthReportValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);

    private static HealthReport Good(HealthState state = HealthState.Healthy, string? reason = null) => new()
    {
        Component = "event_store",
        State = state,
        Reason = reason,
        ObservedAtUtc = Now,
    };

    [Fact]
    public void Healthy_WithoutReason_IsValid() => Assert.True(HealthReportValidator.Validate(Good()).IsValid);

    [Fact]
    public void Null_IsRejected() => Assert.False(HealthReportValidator.Validate(null).IsValid);

    [Theory]
    [InlineData(HealthState.Unknown)]
    [InlineData(HealthState.Degraded)]
    [InlineData(HealthState.Unhealthy)]
    public void NonHealthy_RequiresReason(HealthState state)
    {
        Assert.False(HealthReportValidator.Validate(Good(state)).IsValid);
        Assert.True(HealthReportValidator.Validate(Good(state, "sensor lost events")).IsValid);
    }

    [Fact]
    public void UndefinedState_IsRejected() =>
        Assert.False(HealthReportValidator.Validate(Good((HealthState)77, "x")).IsValid);

    [Theory]
    [InlineData("")]
    [InlineData("Event-Store")]
    [InlineData("event store")]
    [InlineData("event_store\n")]
    public void BadComponent_IsRejected(string name) =>
        Assert.False(HealthReportValidator.Validate(Good() with { Component = name }).IsValid);

    [Fact]
    public void NonUtcTime_IsRejected() =>
        Assert.False(HealthReportValidator.Validate(Good() with { ObservedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(8)) }).IsValid);

    [Fact]
    public void ReasonWithControlCharsOrTooLong_IsRejected()
    {
        Assert.False(HealthReportValidator.Validate(Good(HealthState.Degraded, "bad\u001breason")).IsValid);
        Assert.False(HealthReportValidator.Validate(Good(HealthState.Degraded, new string('x', HealthReportValidator.MaxReasonLength + 1))).IsValid);
    }

    [Fact]
    public void Counters_AreBounded_AndMustBeNonNegativeWithValidNames()
    {
        Assert.True(HealthReportValidator.Validate(Good() with { Counters = new Dictionary<string, long> { ["dropped_events"] = 0 } }).IsValid);
        Assert.False(HealthReportValidator.Validate(Good() with { Counters = new Dictionary<string, long> { ["dropped_events"] = -1 } }).IsValid);
        Assert.False(HealthReportValidator.Validate(Good() with { Counters = new Dictionary<string, long> { ["Bad Name"] = 1 } }).IsValid);
        var many = new Dictionary<string, long>();
        for (var i = 0; i <= HealthReportValidator.MaxCounterCount; i++)
        {
            many[$"c{i}"] = 0;
        }

        Assert.False(HealthReportValidator.Validate(Good() with { Counters = many }).IsValid);
    }
}
