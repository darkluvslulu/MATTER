using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Telemetry;

namespace Matter.ProcessIntelligence;

/// <summary>
/// Gathers process metadata off the process-creation path. Requests are queued without blocking; if the queue is
/// full the request is refused and counted. The worker emits <see cref="ProcessEnrichedPayload"/> events through the
/// normal telemetry framework, so enrichment is sequenced, gap-accounted and supervised like any other collector.
/// </summary>
public sealed class ProcessEnrichmentCollector : ITelemetryCollector, IEnrichmentScheduler
{
    private readonly ProcessMetadataProvider _provider;
    private readonly EnrichmentOptions _options;
    private readonly Channel<EnrichmentRequest> _queue;
    private long _requested;
    private long _refused;
    private long _completed;
    private long _cheapOnly;

    public ProcessEnrichmentCollector(ProcessMetadataProvider provider, EnrichmentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _provider = provider;
        _options = options ?? new EnrichmentOptions();
        ArgumentOutOfRangeException.ThrowIfLessThan(_options.QueueCapacity, 1);
        _queue = Channel.CreateBounded<EnrichmentRequest>(new BoundedChannelOptions(_options.QueueCapacity)
        {
            // Wait, not DropWrite: with DropWrite a full channel silently discards the item yet TryWrite still reports success,
            // which would hide the loss. With Wait, TryWrite returns false when full and we count the refusal.
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        });
    }

    public CollectorDescriptor Descriptor { get; } = new("process_enrichment", "1", TelemetrySource.ProcessEnrichment, "process_metadata");

    public long Requested => Interlocked.Read(ref _requested);

    public long Refused => Interlocked.Read(ref _refused);

    public long Completed => Interlocked.Read(ref _completed);

    /// <summary>Requests completed without hashing because the pipeline was under pressure.</summary>
    public long CompletedWithoutFileContent => Interlocked.Read(ref _cheapOnly);

    public bool TrySchedule(ProcessIdentity identity, string? imagePath)
    {
        ArgumentNullException.ThrowIfNull(identity);
        Interlocked.Increment(ref _requested);
        if (_queue.Writer.TryWrite(new EnrichmentRequest(identity, imagePath)))
        {
            return true;
        }

        Interlocked.Increment(ref _refused);
        return false;
    }

    public async Task RunAsync(ITelemetryContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        await foreach (var request in _queue.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            await ProcessOneAsync(request, context, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Handles one request. Exposed so tests can drive the worker deterministically.</summary>
    public async Task ProcessOneAsync(EnrichmentRequest request, ITelemetryContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        var expensive = context.Pressure < _options.ShedExpensiveWorkAtPressure;
        if (!expensive)
        {
            Interlocked.Increment(ref _cheapOnly);
        }

        // File reads can be slow; run them on the thread pool so a slow disk never stalls the caller's thread.
        var payload = await Task.Run(() => _provider.Collect(request, expensive, cancellationToken), cancellationToken).ConfigureAwait(false);
        var now = context.Time.GetUtcNow();
        var outcome = context.Emit(new TelemetryDraft
        {
            DedupKey = $"proc:enrich:{request.Identity.ProcessId}:{request.Identity.StartTimeUtc.UtcTicks}",
            SourceTimeUtc = now,
            TimeBasis = TimeBasis.Observed,
            Subject = request.Identity,
            Payload = payload,
        });
        if (outcome == EmitOutcome.Accepted)
        {
            Interlocked.Increment(ref _completed);
        }
    }
}
