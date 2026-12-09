using System;
using System.Text.Json;
using Matter.Contracts;
using Xunit;

namespace Matter.Telemetry.Tests;

public sealed class ContractSerializationTests
{
    [Fact]
    public void Events_round_trip_through_json_with_their_payload_type()
    {
        var original = Make.Event(7, payload: new ServiceInstalledPayload { ServiceName = "svc", ImagePath = "C:\\x.exe" });
        var json = JsonSerializer.Serialize(original);
        var back = JsonSerializer.Deserialize<TelemetryEvent>(json);
        Assert.NotNull(back);
        var payload = Assert.IsType<ServiceInstalledPayload>(back.Payload);
        Assert.Equal("svc", payload.ServiceName);
        Assert.Equal(original.CollectorSequence, back.CollectorSequence);
        Assert.Equal(original.SourceTimeUtc, back.SourceTimeUtc);
    }

    [Fact]
    public void Unknown_payload_discriminator_is_rejected()
    {
        var json = JsonSerializer.Serialize(Make.Event(1, payload: new ProcessExitedPayload()));
        var tampered = json.Replace("process.exited", "evil_payload", StringComparison.Ordinal);
        Assert.NotEqual(json, tampered);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<TelemetryEvent>(tampered));
    }

    [Fact]
    public void Missing_required_fields_are_rejected()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<TelemetryEvent>("{\"SchemaVersion\":1}"));
    }

    [Fact]
    public void Enrichment_payload_round_trips_with_every_group()
    {
        var payload = new ProcessEnrichedPayload
        {
            ImagePathState = MetadataState.Available,
            ImagePath = "C:\\x.exe",
            Hash = new FileHashInfo { State = MetadataState.Available, Sha256 = new string('A', 64), FileLength = 10 },
            Signature = new SignatureInfo { State = MetadataState.Available, Kind = SignatureKind.EmbeddedUnverified, PublisherSubject = "CN=Example" },
            Security = new SecurityContextInfo { State = MetadataState.Available, UserSid = "S-1-5-18", Integrity = IntegrityLevel.System, IsElevated = true, SessionId = 0 },
            CommandLine = new CommandLineInfo { State = MetadataState.NotRequested },
        };
        var json = JsonSerializer.Serialize(Make.Event(1, payload: payload));
        Assert.Contains("process.enriched", json, StringComparison.Ordinal);
        var back = Assert.IsType<ProcessEnrichedPayload>(JsonSerializer.Deserialize<TelemetryEvent>(json)!.Payload);
        Assert.Equal(IntegrityLevel.System, back.Security.Integrity);
        Assert.Equal(SignatureKind.EmbeddedUnverified, back.Signature.Kind);
    }
}
