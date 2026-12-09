using System;
using System.Collections.Generic;
using Matter.Contracts;

namespace Matter.Telemetry;

/// <summary>
/// Single-consumer ordering stage: validate, deduplicate, hold briefly for reordering, release in source-time
/// order with delivery notes, and turn detected losses into gap events. Not thread-safe except for the gap tracker.
/// </summary>
public sealed class TelemetryProcessor
{
    public const string PipelineCollectorId = "matter.pipeline";

    private readonly TelemetryOptions _options;
    private readonly TimeProvider _time;
    private readonly TelemetryCounters _counters;
    private readonly DuplicateFilter _dedup;
    private readonly SequenceGapTracker _gaps;
    private readonly List<Held> _held = [];
    private readonly CollectorDescriptor _pipelineDescriptor = new(PipelineCollectorId, "1", TelemetrySource.Pipeline, "pipeline");
    private readonly Guid _pipelineEpoch = Guid.NewGuid();
    private long _pipelineSequence;
    private DateTimeOffset _watermark = DateTimeOffset.MinValue;

    public TelemetryProcessor(TelemetryOptions options, TimeProvider time, TelemetryCounters counters, SequenceGapTracker gaps)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(counters);
        ArgumentNullException.ThrowIfNull(gaps);
        _options = options;
        _time = time;
        _counters = counters;
        _gaps = gaps;
        _dedup = new DuplicateFilter(options.DedupCapacity, options.DedupTtl);
    }

    public int HeldCount => _held.Count;

    public void Accept(TelemetryEvent? evt)
    {
        var now = _time.GetUtcNow();
        var validation = TelemetryEventValidator.Validate(evt, now, _options.Validation);
        if (!validation.IsValid || evt is null)
        {
            _counters.AddRejected();
            return;
        }

        if (_dedup.IsDuplicate(evt.DedupKey, now))
        {
            _counters.AddDuplicate();
            return;
        }

        _held.Add(new Held(evt, DeliveryNotes.None, now));
    }

    /// <summary>
    /// Releases events whose hold window has elapsed (or all of them when <paramref name="flush"/> is set),
    /// followed by gap events for any losses that passed their grace period.
    /// </summary>
    public IReadOnlyList<ProcessedTelemetry> Release(bool flush)
    {
        var now = _time.GetUtcNow();
        var output = new List<ProcessedTelemetry>();

        var eligible = new List<Held>();
        if (flush)
        {
            eligible.AddRange(_held);
            _held.Clear();
        }
        else
        {
            for (var i = _held.Count - 1; i >= 0; i--)
            {
                if (now - _held[i].ArrivedAt >= _options.ReorderWindow)
                {
                    eligible.Add(_held[i]);
                    _held.RemoveAt(i);
                }
            }

            if (_held.Count > _options.MaxReorderBuffer)
            {
                // Bounded memory wins over perfect ordering: release the longest-held events early.
                _held.Sort(static (a, b) => a.ArrivedAt.CompareTo(b.ArrivedAt));
                var excess = _held.Count - _options.MaxReorderBuffer;
                for (var i = 0; i < excess; i++)
                {
                    _counters.AddReorderOverflow();
                }

                eligible.AddRange(_held.GetRange(0, excess));
                _held.RemoveRange(0, excess);
            }
        }

        eligible.Sort(static (a, b) =>
        {
            var c = a.Event.SourceTimeUtc.CompareTo(b.Event.SourceTimeUtc);
            if (c != 0)
            {
                return c;
            }

            c = string.CompareOrdinal(a.Event.Provenance.CollectorId, b.Event.Provenance.CollectorId);
            return c != 0 ? c : a.Event.CollectorSequence.CompareTo(b.Event.CollectorSequence);
        });

        foreach (var h in eligible)
        {
            var notes = h.Notes;
            if (_gaps.RecordReleased(h.Event.Provenance.CollectorId, h.Event.CollectorEpoch, h.Event.CollectorSequence))
            {
                notes |= DeliveryNotes.OutOfSequence;
                _counters.AddOutOfSequence();
            }

            if (h.Event.SourceTimeUtc < _watermark)
            {
                notes |= DeliveryNotes.Late;
                _counters.AddLate();
            }
            else
            {
                _watermark = h.Event.SourceTimeUtc;
            }

            if (h.Event.Provenance.TimeBasis == TimeBasis.Source)
            {
                var lag = h.Event.CollectedAtUtc - h.Event.SourceTimeUtc;
                if (lag > _options.DelayedThreshold)
                {
                    notes |= DeliveryNotes.Delayed;
                    _counters.AddDelayed();
                }

                if (lag > TimeSpan.Zero)
                {
                    _counters.ObserveLag((long)lag.TotalMilliseconds);
                }
            }

            _counters.AddReleased();
            output.Add(new ProcessedTelemetry { Event = h.Event, Notes = notes, ProcessedAtUtc = now });
        }

        foreach (var finding in _gaps.Sweep(now, _options.ReorderWindow + _options.ReorderWindow))
        {
            output.Add(NewGapEvent(finding.Reason, finding.CollectorId, finding.Missing, finding.StartUtc, finding.EndUtc, now));
        }

        return output;
    }

    /// <summary>Builds a pipeline-origin gap event (used for sink failures and sweeps).</summary>
    public ProcessedTelemetry NewGapEvent(CollectionGapReason reason, string collectorId, long? missing, DateTimeOffset? start, DateTimeOffset end, DateTimeOffset now)
    {
        _counters.AddGapEvent();
        var evt = new TelemetryEvent
        {
            EventId = Guid.NewGuid(),
            DedupKey = $"gap:{Guid.NewGuid():N}",
            Provenance = new TelemetryProvenance
            {
                CollectorId = _pipelineDescriptor.Id,
                CollectorVersion = _pipelineDescriptor.Version,
                Source = _pipelineDescriptor.Source,
                Mechanism = _pipelineDescriptor.Mechanism,
                TimeBasis = TimeBasis.Observed,
            },
            CollectorEpoch = _pipelineEpoch,
            CollectorSequence = ++_pipelineSequence,
            SourceTimeUtc = end,
            CollectedAtUtc = now,
            Payload = new CollectionGapPayload
            {
                Reason = reason,
                AffectedCollectorId = collectorId,
                MissingCount = missing,
                GapStartUtc = start,
                GapEndUtc = end,
            },
        };

        return new ProcessedTelemetry { Event = evt, ProcessedAtUtc = now };
    }

    private sealed record Held(TelemetryEvent Event, DeliveryNotes Notes, DateTimeOffset ArrivedAt);
}
