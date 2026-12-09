using System;
using System.Linq;
using Matter.Contracts;
using Xunit;

namespace Matter.Telemetry.Tests;

public sealed class ValidatorTests
{
    private static readonly DateTimeOffset Now = Make.Base.AddMinutes(1);
    private static readonly TelemetryValidationOptions AllowSynthetic = new() { AllowSyntheticSource = true };

    private static bool IsValid(TelemetryEvent? e, TelemetryValidationOptions? o = null) => TelemetryEventValidator.Validate(e, Now, o ?? AllowSynthetic).IsValid;

    [Fact]
    public void Valid_event_passes() => Assert.True(IsValid(Make.Event(1)));

    [Fact]
    public void Null_event_fails() => Assert.False(IsValid(null));

    [Fact]
    public void Synthetic_source_is_rejected_by_default() => Assert.False(IsValid(Make.Event(1), new TelemetryValidationOptions()));

    [Fact]
    public void Sequence_below_one_is_rejected() => Assert.False(IsValid(Make.Event(0)));

    [Fact]
    public void Unknown_schema_version_is_rejected() => Assert.False(IsValid(Make.Event(1) with { SchemaVersion = 2 }));

    [Fact]
    public void Empty_event_id_is_rejected() => Assert.False(IsValid(Make.Event(1) with { EventId = Guid.Empty }));

    [Fact]
    public void Future_source_time_beyond_skew_is_rejected() => Assert.False(IsValid(Make.Event(1, sourceOffset: TimeSpan.FromMinutes(30))));

    [Fact]
    public void Future_source_time_within_skew_is_accepted() => Assert.True(IsValid(Make.Event(1, sourceOffset: TimeSpan.FromMinutes(5))));

    [Fact]
    public void Ancient_source_time_is_rejected() => Assert.False(IsValid(Make.Event(1) with { SourceTimeUtc = new DateTimeOffset(1999, 1, 1, 0, 0, 0, TimeSpan.Zero) }));

    [Fact]
    public void Non_utc_offset_is_rejected() => Assert.False(IsValid(Make.Event(1) with { SourceTimeUtc = Make.Base.ToOffset(TimeSpan.FromHours(8)) }));

    [Fact]
    public void Control_characters_in_dedup_key_are_rejected() => Assert.False(IsValid(Make.Event(1, dedup: "a\nb")));

    [Fact]
    public void Oversized_dedup_key_is_rejected() => Assert.False(IsValid(Make.Event(1, dedup: new string('a', 257))));

    [Fact]
    public void Unknown_payload_type_is_rejected() => Assert.False(IsValid(Make.Event(1, payload: new UnknownPayload())));

    [Fact]
    public void Undefined_enum_values_are_rejected()
    {
        Assert.False(IsValid(Make.Event(1, payload: new LogonPayload { Outcome = (LogonOutcome)99, LogonType = 3 })));
        Assert.False(IsValid(Make.Event(1, payload: new CollectionGapPayload { Reason = (CollectionGapReason)99, AffectedCollectorId = "x" })));
    }

    [Fact]
    public void Task_hash_must_be_upper_hex_sha256()
    {
        TelemetryPayload Task(string? h) => new ScheduledTaskChangedPayload { Change = ScheduledTaskChange.Created, TaskName = "\\t", DefinitionSha256 = h };
        Assert.True(IsValid(Make.Event(1, payload: Task(new string('A', 64)))));
        Assert.False(IsValid(Make.Event(1, payload: Task(new string('a', 64)))));
        Assert.False(IsValid(Make.Event(1, payload: Task("ABC"))));
    }

    [Fact]
    public void Gap_ending_before_it_starts_is_rejected()
    {
        var p = new CollectionGapPayload { Reason = CollectionGapReason.SequenceGap, AffectedCollectorId = "x", GapStartUtc = Make.Base.AddSeconds(5), GapEndUtc = Make.Base };
        Assert.False(IsValid(Make.Event(1, payload: p)));
    }

    [Fact]
    public void Negative_process_id_is_rejected()
    {
        var evt = Make.Event(1) with { Subject = new ProcessIdentity { ProcessId = -1, StartTimeUtc = Make.Base } };
        Assert.False(IsValid(evt));
    }

    [Fact]
    public void Errors_are_reported_not_truncated()
    {
        var result = TelemetryEventValidator.Validate(Make.Event(0, dedup: "a\nb"), Now, AllowSynthetic);
        Assert.True(result.Errors.Count >= 2);
        Assert.All(result.Errors, e => Assert.False(string.IsNullOrWhiteSpace(e)));
        Assert.Contains(result.Errors, e => e.Contains("sequence", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Errors, e => e.Length == 0);
        Assert.NotEmpty(result.Errors.Distinct());
    }

    private sealed record UnknownPayload : TelemetryPayload;
}
