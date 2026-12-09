using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Matter.Telemetry;

/// <summary>
/// Bounded multi-producer, single-consumer queue with one fixed-capacity FIFO per priority class. Producers never
/// block: when a class is full the item is rejected and counted. Consumption order is highest class first, so
/// under sustained overload the lowest classes are shed first and high classes are not displaced.
/// </summary>
public sealed class PriorityIngestBuffer<T> : IDisposable
{
    private readonly Queue<T>[] _queues = new Queue<T>[TelemetryPriorities.Count];
    private readonly int[] _capacity;
    private readonly long[] _enqueued = new long[TelemetryPriorities.Count];
    private readonly long[] _dropped = new long[TelemetryPriorities.Count];
    private readonly int[] _highWater = new int[TelemetryPriorities.Count];
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _signal = new(0);

    public PriorityIngestBuffer(int lowCapacity, int normalCapacity, int highCapacity, int criticalCapacity)
    {
        _capacity = [lowCapacity, normalCapacity, highCapacity, criticalCapacity];
        for (var i = 0; i < _capacity.Length; i++)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(_capacity[i], 1);
            _queues[i] = new Queue<T>(Math.Min(_capacity[i], 256));
        }
    }

    /// <summary>Fullest class as a fraction of its capacity, from 0 to 1. Collectors use it to slow down.</summary>
    public double Pressure
    {
        get
        {
            lock (_gate)
            {
                var max = 0.0;
                for (var i = 0; i < _queues.Length; i++)
                {
                    max = Math.Max(max, (double)_queues[i].Count / _capacity[i]);
                }

                return max;
            }
        }
    }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                var total = 0;
                foreach (var q in _queues)
                {
                    total += q.Count;
                }

                return total;
            }
        }
    }

    public int CapacityTotal
    {
        get
        {
            var total = 0;
            foreach (var c in _capacity)
            {
                total += c;
            }

            return total;
        }
    }

    public long Dropped(TelemetryPriority priority)
    {
        lock (_gate)
        {
            return _dropped[(int)priority];
        }
    }

    public long Enqueued(TelemetryPriority priority)
    {
        lock (_gate)
        {
            return _enqueued[(int)priority];
        }
    }

    public int HighWaterMark(TelemetryPriority priority)
    {
        lock (_gate)
        {
            return _highWater[(int)priority];
        }
    }

    public bool TryEnqueue(TelemetryPriority priority, T item)
    {
        var index = (int)priority;
        if ((uint)index >= (uint)_queues.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(priority));
        }

        lock (_gate)
        {
            var q = _queues[index];
            if (q.Count >= _capacity[index])
            {
                _dropped[index]++;
                return false;
            }

            q.Enqueue(item);
            _enqueued[index]++;
            if (q.Count > _highWater[index])
            {
                _highWater[index] = q.Count;
            }
        }

        _signal.Release();
        return true;
    }

    public bool TryDequeue(out T item, out TelemetryPriority priority)
    {
        lock (_gate)
        {
            for (var i = _queues.Length - 1; i >= 0; i--)
            {
                if (_queues[i].TryDequeue(out item!))
                {
                    priority = (TelemetryPriority)i;
                    return true;
                }
            }
        }

        item = default!;
        priority = TelemetryPriority.Low;
        return false;
    }

    /// <summary>Waits until an item may be available or the timeout elapses. Returns false on timeout.</summary>
    public async Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        // The semaphore counts enqueues, so it can run ahead of the queue after TryDequeue calls that did not wait.
        // Callers always drain with TryDequeue, so a spurious wake-up only costs one empty drain.
        return await _signal.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose() => _signal.Dispose();
}
