using System;
using System.Collections.Generic;

namespace Matter.Detection;

/// <summary>Least-recently-used map with a hard key limit. Not thread-safe; the engine serialises access.</summary>
internal sealed class LruMap<TValue>
{
    private readonly Dictionary<string, LinkedListNode<KeyValuePair<string, TValue>>> _map = new(StringComparer.Ordinal);
    private readonly LinkedList<KeyValuePair<string, TValue>> _order = new();
    private readonly int _maxKeys;

    public LruMap(int maxKeys)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxKeys, 1);
        _maxKeys = maxKeys;
    }

    public int Count => _map.Count;

    public long Evicted { get; private set; }

    public bool TryGet(string key, out TValue value)
    {
        if (_map.TryGetValue(key, out var node))
        {
            _order.Remove(node);
            _order.AddLast(node);
            value = node.Value.Value;
            return true;
        }

        value = default!;
        return false;
    }

    public void Set(string key, TValue value)
    {
        if (_map.TryGetValue(key, out var existing))
        {
            _order.Remove(existing);
            _map.Remove(key);
        }
        else if (_map.Count >= _maxKeys)
        {
            var oldest = _order.First!;
            _order.RemoveFirst();
            _map.Remove(oldest.Value.Key);
            Evicted++;
        }

        _map[key] = _order.AddLast(new KeyValuePair<string, TValue>(key, value));
    }

    public void Remove(string key)
    {
        if (_map.Remove(key, out var node))
        {
            _order.Remove(node);
        }
    }

    public void Clear()
    {
        _map.Clear();
        _order.Clear();
    }
}

/// <summary>What a window counter saw when an event was recorded.</summary>
public readonly record struct WindowObservation(int Count, DateTimeOffset Earliest, DateTimeOffset Latest, bool Ignored);

/// <summary>
/// Counts events per key inside a sliding window of event time. Memory is bounded by the key limit and the per-key
/// limit. An event older than the window relative to the newest event for its key is ignored and counted, because it
/// can no longer change the answer.
/// </summary>
public sealed class TimeWindowCounter : IKeyCounted, IClearable
{
    private readonly LruMap<List<DateTimeOffset>> _keys;
    private readonly TimeSpan _window;
    private readonly int _maxPerKey;

    internal TimeWindowCounter(TimeSpan window, int maxKeys, int maxPerKey)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(window, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxPerKey, 1);
        _window = window;
        _maxPerKey = maxPerKey;
        _keys = new LruMap<List<DateTimeOffset>>(maxKeys);
        var capacity = (long)maxKeys * maxPerKey;
        Capacity = capacity <= int.MaxValue ? (int)capacity : throw new InvalidOperationException("The requested counter capacity is too large.");
    }

    public int KeyCount => _keys.Count;

    public long KeysEvicted => _keys.Evicted;

    public long IgnoredLateEvents { get; private set; }

    public long EventsDroppedAtPerKeyLimit { get; private set; }

    internal int Capacity { get; }

    public WindowObservation Record(string key, DateTimeOffset time)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        if (!_keys.TryGet(key, out var list))
        {
            list = [];
            _keys.Set(key, list);
        }

        if (list.Count > 0 && time <= list[^1] - _window)
        {
            IgnoredLateEvents++;
            return Summarise(list, ignored: true);
        }

        var index = list.BinarySearch(time);
        list.Insert(index < 0 ? ~index : index, time);
        var cutoff = list[^1] - _window;
        var drop = 0;
        while (drop < list.Count && list[drop] <= cutoff)
        {
            drop++;
        }

        if (drop > 0)
        {
            list.RemoveRange(0, drop);
        }

        while (list.Count > _maxPerKey)
        {
            list.RemoveAt(0);
            EventsDroppedAtPerKeyLimit++;
        }

        return Summarise(list, ignored: false);
    }

    private static WindowObservation Summarise(List<DateTimeOffset> list, bool ignored) =>
        list.Count == 0 ? new WindowObservation(0, default, default, ignored) : new WindowObservation(list.Count, list[0], list[^1], ignored);

    internal void Clear() => _keys.Clear();

    void IClearable.Clear() => Clear();
}

/// <summary>Remembers one value per key for a limited event-time lifetime. Bounded by the key limit.</summary>
public sealed class TimedStore<TValue> : IKeyCounted, IClearable
{
    private readonly LruMap<(DateTimeOffset Time, TValue Value)> _map;
    private readonly TimeSpan _ttl;

    internal TimedStore(TimeSpan ttl, int maxKeys)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ttl, TimeSpan.Zero);
        _ttl = ttl;
        _map = new LruMap<(DateTimeOffset, TValue)>(maxKeys);
        Capacity = maxKeys;
    }

    internal int Capacity { get; }

    public int KeyCount => _map.Count;

    public long KeysEvicted => _map.Evicted;

    public void Put(string key, DateTimeOffset time, TValue value)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        _map.Set(key, (time, value));
    }

    /// <summary>
    /// Returns the stored value if it was stored at or before <paramref name="at"/> and no longer ago than the lifetime.
    /// A value from the future of <paramref name="at"/> is not returned, so order of arrival cannot invent a sequence.
    /// </summary>
    public bool TryGetEarlier(string key, DateTimeOffset at, out TValue value, out DateTimeOffset storedAt)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        if (_map.TryGet(key, out var entry) && entry.Time <= at && at - entry.Time <= _ttl)
        {
            value = entry.Value;
            storedAt = entry.Time;
            return true;
        }

        value = default!;
        storedAt = default;
        return false;
    }

    /// <summary>Returns the stored value if it was stored at or after <paramref name="at"/>, no later than the lifetime after it.</summary>
    public bool TryGetLater(string key, DateTimeOffset at, out TValue value, out DateTimeOffset storedAt)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        if (_map.TryGet(key, out var entry) && entry.Time >= at && entry.Time - at <= _ttl)
        {
            value = entry.Value;
            storedAt = entry.Time;
            return true;
        }

        value = default!;
        storedAt = default;
        return false;
    }

    internal void Clear() => _map.Clear();

    void IClearable.Clear() => Clear();
}

/// <summary>
/// Owns all state a rule keeps between evaluations. State is created by name, has declared capacity, and the total
/// of declared capacity is checked against the rule's budget. State is discarded when a rule is disabled.
/// </summary>
public sealed class RuleStateStore
{
    private readonly Dictionary<string, object> _items = new(StringComparer.Ordinal);
    private readonly int _maxEntries;
    private int _declared;

    public RuleStateStore(int maxEntries) => _maxEntries = maxEntries;

    public int DeclaredCapacity => _declared;

    /// <summary>Entries currently held, across all state.</summary>
    public int CurrentEntries
    {
        get
        {
            var total = 0;
            foreach (var item in _items.Values)
            {
                total += item is IKeyCounted k ? k.KeyCount : 0;
            }

            return total;
        }
    }

    public TimeWindowCounter Counter(string name, TimeSpan window, int maxKeys, int maxEventsPerKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (_items.TryGetValue(name, out var existing))
        {
            return existing as TimeWindowCounter ?? throw new InvalidOperationException($"State '{name}' exists with a different type.");
        }

        var counter = new TimeWindowCounter(window, maxKeys, maxEventsPerKey);
        Declare(counter.Capacity);
        _items[name] = counter;
        return counter;
    }

    public TimedStore<TValue> Store<TValue>(string name, TimeSpan ttl, int maxKeys)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (_items.TryGetValue(name, out var existing))
        {
            return existing as TimedStore<TValue> ?? throw new InvalidOperationException($"State '{name}' exists with a different type.");
        }

        var store = new TimedStore<TValue>(ttl, maxKeys);
        Declare(store.Capacity);
        _items[name] = store;
        return store;
    }

    private void Declare(int capacity)
    {
        if (capacity > _maxEntries - _declared)
        {
            throw new InvalidOperationException("The rule declared more state capacity than its budget allows.");
        }

        _declared += capacity;
    }

    public void Clear()
    {
        foreach (var item in _items.Values)
        {
            if (item is IClearable x)
            {
                x.Clear();
            }
        }
    }
}

internal interface IKeyCounted
{
    int KeyCount { get; }
}

internal interface IClearable
{
    void Clear();
}
