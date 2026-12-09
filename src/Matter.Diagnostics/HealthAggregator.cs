using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;

namespace Matter.Diagnostics;

/// <summary>Combined health of a set of components.</summary>
public sealed record HealthSummary(HealthState Overall, IReadOnlyList<HealthReport> Reports);

/// <summary>
/// Runs health checks concurrently and combines them fail-closed:
/// a check that throws, times out, returns null or returns a malformed or mislabelled report is Unhealthy, never skipped.
/// Overall state is the most severe component state (Healthy &lt; Unknown &lt; Degraded &lt; Unhealthy);
/// an empty set of checks is Unknown, because nothing has been shown to be healthy.
/// </summary>
public sealed class HealthAggregator
{
    private readonly TimeProvider _time;
    private readonly TimeSpan _perCheckTimeout;

    public HealthAggregator(TimeProvider time, TimeSpan perCheckTimeout)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(perCheckTimeout, TimeSpan.Zero);
        _time = time;
        _perCheckTimeout = perCheckTimeout;
    }

    /// <exception cref="OperationCanceledException">The caller cancelled; partial results are not returned.</exception>
    public async Task<HealthSummary> RunAsync(IReadOnlyCollection<IHealthCheck> checks, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(checks);
        if (checks.Count == 0)
        {
            return new HealthSummary(HealthState.Unknown, []);
        }

        var tasks = checks.Select(c => RunOneAsync(c, cancellationToken)).ToArray();
        var reports = await Task.WhenAll(tasks).ConfigureAwait(false);
        var overall = reports.Select(r => r.State).MaxBy(Severity);
        return new HealthSummary(overall, reports);
    }

    private static int Severity(HealthState state) => state switch
    {
        HealthState.Healthy => 0,
        HealthState.Unknown => 1,
        HealthState.Degraded => 2,
        _ => 3, // Unhealthy and any undefined value
    };

    private async Task<HealthReport> RunOneAsync(IHealthCheck? check, CancellationToken callerToken)
    {
        if (check is null)
        {
            return Unhealthy("unknown", "a null health check was registered");
        }

        string component;
        try
        {
            component = check.Component;
        }
#pragma warning disable CA1031 // A faulty third-party check must not abort aggregation; the failure is reported as Unhealthy.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Unhealthy("unknown", $"component name unavailable ({ex.GetType().Name})");
        }

        using var timeoutSource = new CancellationTokenSource(_perCheckTimeout, _time);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(callerToken, timeoutSource.Token);

        HealthReport? report;
        try
        {
            report = await check.CheckAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return Unhealthy(component, "health check timed out");
        }
#pragma warning disable CA1031 // See above: any other failure is a health failure, reported by type only (messages may carry sensitive data).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Unhealthy(component, $"health check threw {ex.GetType().Name}");
        }

        if (!HealthReportValidator.Validate(report).IsValid)
        {
            return Unhealthy(component, "health check returned a malformed report");
        }

        return report!.Component == component
            ? report
            : Unhealthy(component, "health check reported a different component name");
    }

    private HealthReport Unhealthy(string component, string reason) => new()
    {
        Component = component,
        State = HealthState.Unhealthy,
        Reason = reason,
        ObservedAtUtc = _time.GetUtcNow(),
    };
}
