using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Core;

namespace Matter.Telemetry;

/// <summary>
/// Durable destination for validated telemetry. A batch is written atomically or not at all. Failure is reported as a
/// <see cref="Result"/>; the pipeline owns retry and loss accounting.
/// </summary>
public interface ITelemetrySink
{
    ValueTask<Result> WriteBatchAsync(IReadOnlyList<ProcessedTelemetry> batch, CancellationToken cancellationToken);
}
