using System;
using System.Collections.Generic;
using Matter.Contracts;
using Xunit;

namespace Matter.Contracts.Tests;

public class SecurityEventValidatorTests
{
    private static SecurityEvent Valid(Action<Builder>? tweak = null)
    {
        var b = new Builder();
        tweak?.Invoke(b);
        return new SecurityEvent
        {
            SchemaVersion = b.SchemaVersion,
            EventId = b.EventId,
            ObservedAtUtc = b.Time,
            Sequence = b.Sequence,
            Source = b.Source,
            Kind = b.Kind,
            Severity = b.Severity,
            Trust = b.Trust,
            Subject = b.Subject,
            Attributes = b.Attributes,
        };
    }

    private sealed class Builder
    {
        public int SchemaVersion = SecurityEvent.CurrentSchemaVersion;
        public Guid EventId = Guid.NewGuid();
        public DateTimeOffset Time = new(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);
        public long Sequence = 1;
        public EventSource Source = EventSource.ProcessSensor;
        public string Kind = "process.start";
        public EventSeverity Severity = EventSeverity.Informational;
        public EventTrust Trust = EventTrust.Unverified;
        public string? Subject = "C:\\Windows\\System32\\cmd.exe";
        public IReadOnlyDictionary<string, string> Attributes = new Dictionary<string, string> { ["pid"] = "4242" };
    }

    [Fact]
    public void WellFormedEvent_IsValid() => Assert.True(SecurityEventValidator.Validate(Valid()).IsValid);

    [Fact]
    public void NullEvent_IsRejected() => Assert.False(SecurityEventValidator.Validate(null).IsValid);

    [Fact]
    public void DefaultTrust_IsUnverified() => Assert.Equal(EventTrust.Unverified, Valid().Trust);

    [Fact]
    public void WrongSchemaVersion_IsRejected() =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.SchemaVersion = 99)).IsValid);

    [Fact]
    public void EmptyEventId_IsRejected() =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.EventId = Guid.Empty)).IsValid);

    [Fact]
    public void NonUtcTimestamp_IsRejected() =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Time = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(8)))).IsValid);

    [Fact]
    public void NegativeSequence_IsRejected() =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Sequence = -1)).IsValid);

    [Theory]
    [InlineData(EventSource.Unknown)]
    [InlineData((EventSource)999)]
    public void UnknownSource_IsRejected(EventSource source) =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Source = source)).IsValid);

    [Fact]
    public void UndefinedSeverityOrTrust_IsRejected()
    {
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Severity = (EventSeverity)42)).IsValid);
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Trust = (EventTrust)42)).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("process")]
    [InlineData("Process.Start")]
    [InlineData("process..start")]
    [InlineData("process.start\n")]
    [InlineData("1process.start")]
    public void MalformedKind_IsRejected(string kind) =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Kind = kind)).IsValid);

    [Fact]
    public void OverlongKind_IsRejected() =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Kind = "a." + new string('b', 100))).IsValid);

    [Fact]
    public void SubjectWithControlCharacters_IsRejected() =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Subject = "evil\u001b[2Jname")).IsValid);

    [Fact]
    public void OverlongSubject_IsRejected() =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Subject = new string('x', SecurityEventValidator.MaxSubjectLength + 1))).IsValid);

    [Fact]
    public void NullSubject_IsAllowed() =>
        Assert.True(SecurityEventValidator.Validate(Valid(b => b.Subject = null)).IsValid);

    [Fact]
    public void TooManyAttributes_IsRejected()
    {
        var attrs = new Dictionary<string, string>();
        for (var i = 0; i <= SecurityEventValidator.MaxAttributeCount; i++)
        {
            attrs[$"k{i}"] = "v";
        }

        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Attributes = attrs)).IsValid);
    }

    [Theory]
    [InlineData("Bad-Key")]
    [InlineData("")]
    [InlineData("has space")]
    public void InvalidAttributeKey_IsRejected(string key) =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Attributes = new Dictionary<string, string> { [key] = "v" })).IsValid);

    [Fact]
    public void AttributeValueWithControlCharacters_IsRejected() =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Attributes = new Dictionary<string, string> { ["cmd"] = "a\0b" })).IsValid);

    [Fact]
    public void OverlongAttributeValue_IsRejected() =>
        Assert.False(SecurityEventValidator.Validate(Valid(b => b.Attributes = new Dictionary<string, string> { ["cmd"] = new string('x', 1025) })).IsValid);

    [Fact]
    public void MultipleProblems_AreAllReported()
    {
        var result = SecurityEventValidator.Validate(Valid(b => { b.Sequence = -1; b.Kind = "BAD"; }));
        Assert.True(result.Errors.Count >= 2);
    }
}
