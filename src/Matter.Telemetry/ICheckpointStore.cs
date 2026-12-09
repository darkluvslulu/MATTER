using System.Collections.Generic;
using Matter.Core;

namespace Matter.Telemetry;

/// <summary>Small durable key/value store that lets a collector resume after a restart.</summary>
public interface ICheckpointStore
{
    Result<long?> Load(string key);

    Result Save(string key, long value);
}

/// <summary>Non-durable store, used when persistence is unavailable and in tests. A restart loses its contents.</summary>
public sealed class InMemoryCheckpointStore : ICheckpointStore
{
    private readonly Dictionary<string, long> _values = [];
    private readonly object _gate = new();

    public Result<long?> Load(string key)
    {
        lock (_gate)
        {
            return Result.Success<long?>(_values.TryGetValue(key, out var v) ? v : null);
        }
    }

    public Result Save(string key, long value)
    {
        lock (_gate)
        {
            _values[key] = value;
        }

        return Result.Success();
    }
}
