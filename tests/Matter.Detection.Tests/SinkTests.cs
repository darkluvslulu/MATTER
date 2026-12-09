using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Core;
using Matter.Detection.Experimental;
using Matter.Detection.Validation;
using Matter.ProcessIntelligence;
using Matter.Telemetry;
using Xunit;

namespace Matter.Detection.Tests;

public sealed class SinkTests
{
    private sealed class FakeSink(bool succeed) : ITelemetrySink
    {
        public int Batches { get; private set; }

        public ValueTask<Result> WriteBatchAsync(IReadOnlyList<ProcessedTelemetry> batch, CancellationToken cancellationToken)
        {
            Batches++;
            return ValueTask.FromResult(succeed ? Result.Success() : Result.Failure(new OperationError("test.down", "down")));
        }
    }

    private static (DetectionEngine Detection, ProcessIntelligenceEngine Processes, FakeSink Inner, ITelemetrySink Sink) Wire(bool succeed)
    {
        var clock = new EventClock();
        var processes = new ProcessIntelligenceEngine(time: clock);
        var registry = new RuleRegistry(new RegistryOptions { ValidateOnRegister = false });
        var rule = new OfficeSpawnsScriptInterpreterRule();
        Assert.True(registry.Register(rule).Accepted);
        Assert.Equal(EnableOutcome.Enabled, registry.Enable(rule.Manifest.Id));
        var detection = new DetectionEngine(registry, new ProcessEngineContextSource(processes));
        var inner = new FakeSink(succeed);
        return (detection, processes, inner, new DetectionSink(new ProcessIntelligenceSink(inner, processes), detection));
    }

    private static List<ProcessedTelemetry> PositiveEvents() => ExperimentalRules.All
        .OfType<OfficeSpawnsScriptInterpreterRule>().Single().Validation.Cases.First(c => c.Kind == CaseKind.Positive).Events.ToList();

    [Fact]
    public async Task Events_flow_through_storage_then_process_intelligence_then_detection_to_an_alert()
    {
        var (detection, processes, inner, sink) = Wire(true);
        var result = await sink.WriteBatchAsync(PositiveEvents(), TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);
        Assert.Equal(1, inner.Batches);
        Assert.NotEmpty(detection.GetAlerts());
        Assert.True(processes.GetDiagnostics().EventsApplied > 0);
    }

    [Fact]
    public async Task Nothing_is_evaluated_when_the_inner_sink_fails()
    {
        var (detection, _, _, sink) = Wire(false);
        var result = await sink.WriteBatchAsync(PositiveEvents(), TestContext.Current.CancellationToken);
        Assert.False(result.IsSuccess);
        Assert.Equal(0, detection.GetDiagnostics().EventsReceived);
        Assert.Empty(detection.GetAlerts());
    }

    [Fact]
    public async Task Redelivery_after_a_failure_does_not_double_count()
    {
        var (detection, _, _, sink) = Wire(true);
        var events = PositiveEvents();
        await sink.WriteBatchAsync(events, TestContext.Current.CancellationToken);
        var first = detection.GetAlerts().Sum(a => a.Occurrences);
        await sink.WriteBatchAsync(events, TestContext.Current.CancellationToken);
        Assert.Equal(first, detection.GetAlerts().Sum(a => a.Occurrences));
        Assert.True(detection.GetDiagnostics().DuplicateEvents >= events.Count);
    }
}
