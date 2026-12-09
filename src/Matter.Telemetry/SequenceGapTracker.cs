using System;
using System.Collections.Generic;
using Matter.Contracts;

namespace Matter.Telemetry;

/// <summary>A loss detected by the tracker, to be recorded as a gap event.</summary>
public sealed record GapFinding(string CollectorId, CollectionGapReason Reason, long Missing, DateTimeOffset? StartUtc, DateTimeOffset EndUtc);

/// <summary>
/// Detects missing events per (collector, epoch) stream from the sequence numbers collectors cannot forge.
/// Tolerates reordering: a hole is only reported after a grace period. Events dropped by the ingest buffer are
/// recorded as known losses, so overflow is reported distinctly from silent loss. Thread-safe: producers record
/// drops while the single consumer records arrivals and sweeps.
/// </summary>
public sealed class SequenceGapTracker
{
    private readonly Dictionary<(string Collector, Guid Epoch), Stream> _streams = [];
    private readonly Queue<(string Collector, Guid Epoch)> _creationOrder = new();
    private readonly object _gate = new();
    private readonly int _maxStreams;
    private readonly int _maxAbove;

    public SequenceGapTracker(int maxStreams, int maxAbovePerStream)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxStreams, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAbovePerStream, 1);
        _maxStreams = maxStreams;
        _maxAbove = maxAbovePerStream;
    }

    public int StreamCount
    {
        get
        {
            lock (_gate)
            {
                return _streams.Count;
            }
        }
    }

    /// <summary>
    /// Records that the collector's event with this sequence number reached the ingest buffer. Accounting happens at
    /// the producer side so time spent waiting in the buffer is never mistaken for loss.
    /// </summary>
    public void RecordEnqueued(string collectorId, Guid epoch, long sequence, DateTimeOffset now)
    {
        lock (_gate)
        {
            Absorb(Get(collectorId, epoch), sequence, now);
        }
    }

    /// <summary>Records a release downstream. Returns true if a higher sequence number in the stream was already released.</summary>
    public bool RecordReleased(string collectorId, Guid epoch, long sequence)
    {
        lock (_gate)
        {
            var s = Get(collectorId, epoch);
            var outOfOrder = sequence < s.MaxReleased;
            s.MaxReleased = Math.Max(s.MaxReleased, sequence);
            return outOfOrder;
        }
    }

    /// <summary>Records that the ingest buffer dropped this sequence number.</summary>
    public void RecordDrop(string collectorId, Guid epoch, long sequence, DateTimeOffset now)
    {
        lock (_gate)
        {
            var s = Get(collectorId, epoch);
            if (s.PendingLoss == 0)
            {
                s.LossSince = now;
            }

            s.PendingLoss++;
            Absorb(s, sequence, now);
        }
    }

    /// <summary>Reports losses older than the grace period.</summary>
    public IReadOnlyList<GapFinding> Sweep(DateTimeOffset now, TimeSpan grace)
    {
        var findings = new List<GapFinding>();
        lock (_gate)
        {
            foreach (var ((collector, _), s) in _streams)
            {
                if (s.PendingLoss > 0 && now - s.LossSince >= grace)
                {
                    findings.Add(new GapFinding(collector, CollectionGapReason.QueueOverflow, s.PendingLoss, s.LossSince, now));
                    s.PendingLoss = 0;
                }

                if (s.Above.Count > 0 && (now - s.HoleSince >= grace || s.Above.Count > _maxAbove))
                {
                    var next = s.Above.Min;
                    findings.Add(new GapFinding(collector, CollectionGapReason.SequenceGap, next - s.Next, s.HoleSince, now));
                    s.Next = next;
                    s.Above.Remove(next);
                    s.Next++;
                    Drain(s);
                    s.HoleSince = now;
                }
            }
        }

        return findings;
    }

    private static void Absorb(Stream s, long sequence, DateTimeOffset now)
    {
        if (sequence < s.Next)
        {
            return;
        }

        if (sequence == s.Next)
        {
            s.Next++;
            Drain(s);
            return;
        }

        if (s.Above.Count == 0)
        {
            s.HoleSince = now;
        }

        s.Above.Add(sequence);
    }

    private static void Drain(Stream s)
    {
        while (s.Above.Remove(s.Next))
        {
            s.Next++;
        }
    }

    private Stream Get(string collectorId, Guid epoch)
    {
        var key = (collectorId, epoch);
        if (_streams.TryGetValue(key, out var existing))
        {
            return existing;
        }

        // Evicting a stream forgets its state. A later event from it may then be reported as a gap from
        // sequence 1; that errs on the side of reporting possible loss.
        while (_streams.Count >= _maxStreams && _creationOrder.TryDequeue(out var oldest))
        {
            _streams.Remove(oldest);
        }

        var created = new Stream();
        _streams[key] = created;
        _creationOrder.Enqueue(key);
        return created;
    }

    private sealed class Stream
    {
        public long Next { get; set; } = 1;

        public long MaxReleased { get; set; }

        public SortedSet<long> Above { get; } = [];

        public DateTimeOffset HoleSince { get; set; }

        public long PendingLoss { get; set; }

        public DateTimeOffset LossSince { get; set; }
    }
}
