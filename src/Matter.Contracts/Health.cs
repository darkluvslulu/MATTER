using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Matter.Contracts;

/// <summary>
/// Component health. Ordered by severity for aggregation: Healthy &lt; Unknown &lt; Degraded &lt; Unhealthy.
/// <see cref="Unknown"/> (the zero value) is deliberately not healthy: absence of information never reads as green.
/// </summary>
public enum HealthState
{
    Unknown = 0,
    Healthy = 1,
    Degraded = 2,
    Unhealthy = 3,
}

/// <summary>Point-in-time health observation for one component.</summary>
public sealed record HealthReport
{
    public required string Component { get; init; }

    public required HealthState State { get; init; }

    /// <summary>Human-readable cause. Required for any state other than <see cref="HealthState.Healthy"/>.</summary>
    public string? Reason { get; init; }

    public required DateTimeOffset ObservedAtUtc { get; init; }

    /// <summary>Counters such as dropped events or sequence gaps; a degraded sensor must expose its loss here.</summary>
    public IReadOnlyDictionary<string, long> Counters { get; init; } = EmptyCounters;

    private static readonly Dictionary<string, long> EmptyCounters = new();
}

/// <summary>A component-owned probe. Implementations must be cheap, side-effect free and must honour cancellation.</summary>
public interface IHealthCheck
{
    /// <summary>Stable component name (simple lowercase name such as <c>event_store</c>).</summary>
    string Component { get; }

    ValueTask<HealthReport> CheckAsync(CancellationToken cancellationToken);
}
