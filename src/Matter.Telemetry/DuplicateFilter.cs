using System;
using System.Collections.Generic;

namespace Matter.Telemetry;

/// <summary>Bounded duplicate detector: remembers recent dedup keys for a limited time and a limited count.</summary>
public sealed class DuplicateFilter
{
    private readonly Dictionary<string, DateTimeOffset> _seen = [];
    private readonly Queue<(string Key, DateTimeOffset At)> _order = new();
    private readonly int _capacity;
    private readonly TimeSpan _ttl;

    public DuplicateFilter(int capacity, TimeSpan ttl)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
        _ttl = ttl;
    }

    public int Count => _seen.Count;

    /// <summary>Returns true if the key was already seen inside the retention window; otherwise remembers it.</summary>
    public bool IsDuplicate(string key, DateTimeOffset now)
    {
        Evict(now);
        if (_seen.ContainsKey(key))
        {
            return true;
        }

        _seen[key] = now;
        _order.Enqueue((key, now));
        while (_seen.Count > _capacity && _order.TryDequeue(out var oldest))
        {
            _seen.Remove(oldest.Key);
        }

        return false;
    }

    private void Evict(DateTimeOffset now)
    {
        while (_order.TryPeek(out var head) && now - head.At >= _ttl)
        {
            _order.Dequeue();
            if (_seen.TryGetValue(head.Key, out var at) && at == head.At)
            {
                _seen.Remove(head.Key);
            }
        }
    }
}
