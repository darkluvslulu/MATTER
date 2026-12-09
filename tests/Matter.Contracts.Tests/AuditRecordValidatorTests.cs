using System;
using Matter.Contracts;
using Xunit;

namespace Matter.Contracts.Tests;

public class AuditRecordValidatorTests
{
    private static AuditRecord Good() => new()
    {
        AuditId = Guid.NewGuid(),
        OccurredAtUtc = new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero),
        Sequence = 7,
        Actor = "S-1-5-18",
        Action = "response.quarantine_file",
        Target = @"C:\Users\test\Downloads\sample.bin",
        Outcome = AuditOutcome.Succeeded,
    };

    [Fact]
    public void WellFormed_IsValid() => Assert.True(AuditRecordValidator.Validate(Good()).IsValid);

    [Fact]
    public void Null_IsRejected() => Assert.False(AuditRecordValidator.Validate(null).IsValid);

    [Fact]
    public void BadSchemaVersionOrIdOrSequence_IsRejected()
    {
        Assert.False(AuditRecordValidator.Validate(Good() with { SchemaVersion = 2 }).IsValid);
        Assert.False(AuditRecordValidator.Validate(Good() with { AuditId = Guid.Empty }).IsValid);
        Assert.False(AuditRecordValidator.Validate(Good() with { Sequence = -1 }).IsValid);
    }

    [Fact]
    public void NonUtc_IsRejected() =>
        Assert.False(AuditRecordValidator.Validate(Good() with { OccurredAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(1)) }).IsValid);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("S-1-5\n18")]
    public void BadActor_IsRejected(string actor) =>
        Assert.False(AuditRecordValidator.Validate(Good() with { Actor = actor }).IsValid);

    [Fact]
    public void OverlongActor_IsRejected() =>
        Assert.False(AuditRecordValidator.Validate(Good() with { Actor = new string('S', AuditRecordValidator.MaxActorLength + 1) }).IsValid);

    [Theory]
    [InlineData("")]
    [InlineData("quarantine")]
    [InlineData("Response.Quarantine")]
    [InlineData("response.quarantine\n")]
    public void BadAction_IsRejected(string action) =>
        Assert.False(AuditRecordValidator.Validate(Good() with { Action = action }).IsValid);

    [Fact]
    public void UndefinedOutcome_IsRejected() =>
        Assert.False(AuditRecordValidator.Validate(Good() with { Outcome = (AuditOutcome)9 }).IsValid);

    [Theory]
    [InlineData(AuditOutcome.Denied)]
    [InlineData(AuditOutcome.Failed)]
    public void DeniedOrFailed_RequiresReason(AuditOutcome outcome)
    {
        Assert.False(AuditRecordValidator.Validate(Good() with { Outcome = outcome }).IsValid);
        Assert.True(AuditRecordValidator.Validate(Good() with { Outcome = outcome, Reason = "caller not authorised" }).IsValid);
    }

    [Fact]
    public void TargetAndReasonLimits_AreEnforced()
    {
        Assert.False(AuditRecordValidator.Validate(Good() with { Target = new string('x', AuditRecordValidator.MaxTargetLength + 1) }).IsValid);
        Assert.False(AuditRecordValidator.Validate(Good() with { Target = "a\0b" }).IsValid);
        Assert.False(AuditRecordValidator.Validate(Good() with { Reason = new string('x', AuditRecordValidator.MaxReasonLength + 1) }).IsValid);
    }

    [Fact]
    public void EmptyCorrelationId_IsRejected_ButNullIsFine()
    {
        Assert.False(AuditRecordValidator.Validate(Good() with { CorrelationId = Guid.Empty }).IsValid);
        Assert.True(AuditRecordValidator.Validate(Good() with { CorrelationId = Guid.NewGuid() }).IsValid);
    }
}
