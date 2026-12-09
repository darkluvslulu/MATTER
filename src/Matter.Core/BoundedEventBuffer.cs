using System;
using System.Collections.Generic;
using System.Threading;

namespace Matter.Core;

/// <summary>
/// Fixed-capacity FIFO queue for telemetry. When full it rejects new items and counts the rejection:
/// loss is never silent, and memory use is bounded regardless of producer behaviour.
/// </summary>
public sealed class BoundedEventBuffer<T>
{
    private readonly Queue<T> _items;
    private readonly Lock _gate = new();
    private long _dropped;
    private int _highWaterMark;

    public BoundedEventBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Capacity = capacity;
        _items = new Queue<T>(Math.Min(capacity, 1024));
    }

    public int Capacity { get; }

    public int Count
    {
        get { lock (_gate) { return _items.Count; } }
    }

    /// <summary>Total items rejected because the buffer was full. Consumers must surface this value.</summary>
    public long DroppedCount
    {
        get { lock (_gate) { return _dropped; } }
    }

    public int HighWaterMark
    {
        get { lock (_gate) { return _highWaterMark; } }
    }

    /// <returns>true if accepted; false if rejected (and counted as dropped).</returns>
    public bool TryEnqueue(T item)
    {
        lock (_gate)
        {
            if (_items.Count >= Capacity)
            {
                _dropped++;
                return false;
            }

            _items.Enqueue(item);
            if (_items.Count > _highWaterMark)
            {
                _highWaterMark = _items.Count;
            }

            return true;
        }
    }

    public bool TryDequeue(out T item)
    {
        lock (_gate)
        {
            return _items.TryDequeue(out item!);
        }
    }
}
