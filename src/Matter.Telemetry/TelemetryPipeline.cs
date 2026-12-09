using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Core;

namespace Matter.Telemetry;

/// <summary>
/// Ingest, ordering and persistence of telemetry. Producers call <see cref="TryEnqueue"/> and never block. One
/// consumer calls <see cref="PumpAsync"/> (or <see cref="RunAsync"/>). When the sink fails the pipeline keeps the
/// unwritten batch, stops draining, lets the bounded queues fill and shed by priority, then records the outage
/// as a gap once the sink recovers.
/// </summary>
public sealed class TelemetryPipeline : ITelemetryIngress, IHealthCheck, IDisposable
{
    private readonly TelemetryOptions _options;
    private readonly ITelemetrySink _sink;
    private readonly TimeProvider _time;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly PriorityIngestBuffer<TelemetryEvent> _buffer;
    private readonly SequenceGapTracker _gaps;
    private readonly TelemetryProcessor _processor;
    private readonly List<ProcessedTelemetry> _outbox = [];
    private long _lastLossTicks;
    private long _sinkDown;
    private long _droppedAtOutageStart;
    private DateTimeOffset _outageStart;
    private string? _lastSinkError;

    public TelemetryPipeline(TelemetryOptions options, ITelemetrySink sink, TimeProvider time, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(time);
        options.Validate();
        _options = options;
        _sink = sink;
        _time = time;
        _delay = delay ?? ((d, ct) => Task.Delay(d, time, ct));
        _buffer = new PriorityIngestBuffer<TelemetryEvent>(options.LowCapacity, options.NormalCapacity, options.HighCapacity, options.CriticalCapacity);
        _gaps = new SequenceGapTracker(options.MaxTrackedStreams, options.MaxDroppedSequencesPerStream);
        Counters = new TelemetryCounters();
        _processor = new TelemetryProcessor(options, time, Counters, _gaps);
    }

    public string Component => "telemetry_pipeline";

    public TelemetryCounters Counters { get; }

    public double Pressure => _buffer.Pressure;

    public int QueueDepth => _buffer.Count;

    public int QueueCapacity => _buffer.CapacityTotal;

    public int HeldForOrdering => _processor.HeldCount;

    public int PendingWrite
    {
        get
        {
            lock (_outbox)
            {
                return _outbox.Count;
            }
        }
    }

    public bool SinkFailing => Interlocked.Read(ref _sinkDown) != 0;

    public bool TryEnqueue(TelemetryEvent telemetryEvent, TelemetryPriority priority)
    {
        ArgumentNullException.ThrowIfNull(telemetryEvent);
        Counters.AddReceived();
        var collectorId = telemetryEvent.Provenance?.CollectorId ?? "unknown";
        if (_buffer.TryEnqueue(priority, telemetryEvent))
        {
            _gaps.RecordEnqueued(collectorId, telemetryEvent.CollectorEpoch, telemetryEvent.CollectorSequence, _time.GetUtcNow());
            return true;
        }

        Counters.AddDropped(priority);
        Interlocked.Exchange(ref _lastLossTicks, _time.GetUtcNow().UtcTicks);
        _gaps.RecordDrop(
            collectorId,
            telemetryEvent.CollectorEpoch,
            telemetryEvent.CollectorSequence,
            _time.GetUtcNow());
        return false;
    }

    /// <summary>One processing step: drain, order, write. Returns the number of events written.</summary>
    public async Task<int> PumpAsync(CancellationToken cancellationToken)
    {
        List<ProcessedTelemetry> toWrite;
        lock (_outbox)
        {
            if (_outbox.Count == 0)
            {
                for (var i = 0; i < _options.BatchSize && _buffer.TryDequeue(out var evt, out _); i++)
                {
                    _processor.Accept(evt);
                }

                _outbox.AddRange(_processor.Release(flush: false));
            }

            toWrite = [.. _outbox];
        }

        if (toWrite.Count == 0)
        {
            return 0;
        }

        var written = await WriteWithRetryAsync(toWrite, cancellationToken).ConfigureAwait(false);
        return written;
    }

    /// <summary>Flushes everything held for ordering and writes it. Used on shutdown and in tests.</summary>
    public async Task<int> FlushAsync(CancellationToken cancellationToken)
    {
        var total = 0;
        while (true)
        {
            lock (_outbox)
            {
                if (_outbox.Count == 0)
                {
                    while (_buffer.TryDequeue(out var evt, out _))
                    {
                        _processor.Accept(evt);
                    }

                    _outbox.AddRange(_processor.Release(flush: true));
                }
            }

            var n = await PumpOutboxAsync(cancellationToken).ConfigureAwait(false);
            if (n == 0)
            {
                return total;
            }

            total += n;
        }
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var n = await PumpAsync(cancellationToken).ConfigureAwait(false);
                if (n == 0 || SinkFailing)
                {
                    await _buffer.WaitAsync(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
                    if (SinkFailing)
                    {
                        await _delay(_options.SinkRetryDelay, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown. Anything still queued is lost on process exit; the next start reports a restart gap.
        }
    }

    public ValueTask<HealthReport> CheckAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var lossTicks = Interlocked.Read(ref _lastLossTicks);
        var recentLoss = lossTicks != 0 && now - new DateTimeOffset(lossTicks, TimeSpan.Zero) < _options.DegradedWindow;
        HealthState state;
        string? reason = null;
        if (SinkFailing)
        {
            state = HealthState.Unhealthy;
            reason = $"telemetry sink is failing ({_lastSinkError ?? "unknown error"}); events are being shed by priority";
        }
        else if (Counters.Dropped(TelemetryPriority.Critical) > 0 && recentLoss)
        {
            state = HealthState.Unhealthy;
            reason = "critical telemetry was dropped";
        }
        else if (recentLoss)
        {
            state = HealthState.Degraded;
            reason = "telemetry was dropped recently because ingest queues were full";
        }
        else
        {
            state = HealthState.Healthy;
        }

        var counters = new Dictionary<string, long>(Counters.ToDictionary())
        {
            ["queue_depth"] = _buffer.Count,
            ["queue_capacity"] = _buffer.CapacityTotal,
            ["held_for_ordering"] = _processor.HeldCount,
        };

        return ValueTask.FromResult(new HealthReport
        {
            Component = Component,
            State = state,
            Reason = reason,
            ObservedAtUtc = now,
            Counters = counters,
        });
    }

    public void Dispose() => _buffer.Dispose();

    private async Task<int> PumpOutboxAsync(CancellationToken cancellationToken)
    {
        List<ProcessedTelemetry> toWrite;
        lock (_outbox)
        {
            toWrite = [.. _outbox];
        }

        return toWrite.Count == 0 ? 0 : await WriteWithRetryAsync(toWrite, cancellationToken).ConfigureAwait(false);
    }

    private async Task<int> WriteWithRetryAsync(List<ProcessedTelemetry> batch, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= _options.MaxSinkAttempts; attempt++)
        {
            var result = await TryWriteAsync(batch, cancellationToken).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                lock (_outbox)
                {
                    _outbox.RemoveRange(0, batch.Count);
                }

                Counters.AddWritten(batch.Count);
                OnSinkRecovered();
                return batch.Count;
            }

            Counters.AddSinkFailure();
            _lastSinkError = result.Error.Code;
            if (Interlocked.Exchange(ref _sinkDown, 1) == 0)
            {
                _outageStart = _time.GetUtcNow();
                _droppedAtOutageStart = Counters.TotalDropped;
            }

            if (attempt < _options.MaxSinkAttempts)
            {
                await _delay(TimeSpan.FromTicks(_options.SinkRetryDelay.Ticks * attempt), cancellationToken).ConfigureAwait(false);
            }
        }

        return 0;
    }

    private async Task<Result> TryWriteAsync(List<ProcessedTelemetry> batch, CancellationToken cancellationToken)
    {
        try
        {
            return await _sink.WriteBatchAsync(batch, cancellationToken).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A faulty sink must not stop collection; the failure is counted, surfaced in health and retried.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            return Result.Failure(new OperationError("telemetry.sink_exception", $"Sink threw {ex.GetType().Name}."));
        }
    }

    private void OnSinkRecovered()
    {
        if (Interlocked.Exchange(ref _sinkDown, 0) == 0)
        {
            return;
        }

        var now = _time.GetUtcNow();
        var lost = Counters.TotalDropped - _droppedAtOutageStart;
        var gap = _processor.NewGapEvent(CollectionGapReason.SinkFailure, TelemetryProcessor.PipelineCollectorId, lost, _outageStart, now, now);
        lock (_outbox)
        {
            _outbox.Add(gap);
        }
    }
}
