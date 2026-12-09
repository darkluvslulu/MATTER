using System;
using Matter.Contracts;

namespace Matter.Telemetry;

/// <summary>
/// Per-run context handed to a collector. Assigns the event id, provenance, epoch and sequence number itself so a
/// collector cannot forge them. The sequence number is assigned before enqueueing, so dropped events leave a gap.
/// </summary>
public sealed class CollectorContext : ITelemetryContext
{
    private readonly CollectorDescriptor _descriptor;
    private readonly ITelemetryIngress _ingress;
    private long _sequence;

    public CollectorContext(CollectorDescriptor descriptor, Guid epoch, ITelemetryIngress ingress, TimeProvider time, ICheckpointStore checkpoints)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(ingress);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(checkpoints);
        _descriptor = descriptor;
        Epoch = epoch;
        _ingress = ingress;
        Time = time;
        Checkpoints = checkpoints;
    }

    public Guid Epoch { get; }

    public string CollectorId => _descriptor.Id;

    public double Pressure => _ingress.Pressure;

    public TimeProvider Time { get; }

    public ICheckpointStore Checkpoints { get; }

    public EmitOutcome Emit(TelemetryDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var sequence = System.Threading.Interlocked.Increment(ref _sequence);
        var evt = new TelemetryEvent
        {
            EventId = Guid.NewGuid(),
            DedupKey = draft.DedupKey,
            Provenance = new TelemetryProvenance
            {
                CollectorId = _descriptor.Id,
                CollectorVersion = _descriptor.Version,
                Source = _descriptor.Source,
                Mechanism = _descriptor.Mechanism,
                TimeBasis = draft.TimeBasis,
                SourceRecordId = draft.SourceRecordId,
            },
            CollectorEpoch = Epoch,
            CollectorSequence = sequence,
            SourceTimeUtc = draft.SourceTimeUtc,
            CollectedAtUtc = Time.GetUtcNow(),
            Subject = draft.Subject,
            Payload = draft.Payload,
        };

        return _ingress.TryEnqueue(evt, TelemetryPriorities.For(draft.Payload)) ? EmitOutcome.Accepted : EmitOutcome.DroppedQueueFull;
    }
}
