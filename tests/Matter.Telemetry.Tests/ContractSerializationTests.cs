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
}
