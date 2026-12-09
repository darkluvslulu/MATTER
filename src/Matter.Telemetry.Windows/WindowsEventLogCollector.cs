using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;

namespace Matter.Telemetry.Windows;

/// <summary>Which events to read from one channel. Only the listed event ids are queried.</summary>
public sealed record EventLogSubscription(string Channel, IReadOnlyList<int> EventIds)
{
    /// <summary>The events MATTER currently maps. Security events additionally require an audit policy MATTER does not change.</summary>
    public static IReadOnlyList<EventLogSubscription> Default { get; } =
    [
        new("System", [7045]),
        new("Security", [4624, 4625, 4698, 4699, 4702]),
    ];
}

public enum SourceAvailability
{
    Available = 0,
    NotFound = 1,
    AccessDenied = 2,
    Error = 3,
}

public sealed record SourceCapability(string Channel, SourceAvailability Availability, string Detail);

/// <summary>
/// Reads selected Windows Event Log records by polling, with a durable record-id checkpoint. The first run starts at
/// the current end of the log (no history is replayed). If the log was cleared or wrapped since the checkpoint, a
/// gap event is emitted. Channels that are missing or unreadable make the collector report
/// <see cref="SourceUnavailableException"/>; it never tries to elevate or change audit policy.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsEventLogCollector : ITelemetryCollector
{
    private readonly IReadOnlyList<EventLogSubscription> _subscriptions;
    private readonly TimeSpan _pollInterval;
    private readonly int _maxPerPoll;

    public WindowsEventLogCollector(IReadOnlyList<EventLogSubscription>? subscriptions = null, TimeSpan? pollInterval = null, int maxPerPoll = 1000)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxPerPoll, 1);
        _subscriptions = subscriptions ?? EventLogSubscription.Default;
        _pollInterval = pollInterval ?? TimeSpan.FromSeconds(2);
        _maxPerPoll = maxPerPoll;
    }

    public CollectorDescriptor Descriptor { get; } = new("windows_event_log", "1", TelemetrySource.WindowsEventLog, "EventLogReader polling");

    /// <summary>Exposed so integration tests can poll one subscription directly.</summary>
    public IReadOnlyList<EventLogSubscription> SubscriptionsForTest => _subscriptions;

    public static string CheckpointKey(string channel) => $"eventlog:{channel.ToUpperInvariant()}";

    /// <summary>Reports whether each channel can be read by the current process, without reading any records.</summary>
    public static IReadOnlyList<SourceCapability> Probe(IEnumerable<string> channels)
    {
        ArgumentNullException.ThrowIfNull(channels);
        return [.. channels.Select(ProbeChannel)];
    }

    public async Task RunAsync(ITelemetryContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var sub in _subscriptions)
        {
            Initialise(context, sub);
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            foreach (var sub in _subscriptions)
            {
                PollOnce(context, sub);
            }

            await Task.Delay(_pollInterval, context.Time, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Reads new records for one subscription and emits drafts. Returns the number of records read.</summary>
    public int PollOnce(ITelemetryContext context, EventLogSubscription sub)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(sub);
        var key = CheckpointKey(sub.Channel);
        var loaded = context.Checkpoints.Load(key);
        if (loaded.IsFailure || loaded.Value is not { } checkpoint)
        {
            throw new InvalidOperationException("The collector checkpoint is unavailable; refusing to guess a start position.");
        }

        var ids = string.Join(" or ", sub.EventIds.Select(i => $"EventID={i.ToString(CultureInfo.InvariantCulture)}"));
        var xpath = $"*[System[({ids}) and EventRecordID > {checkpoint.ToString(CultureInfo.InvariantCulture)}]]";
        var read = 0;
        var maxRecord = checkpoint;
        try
        {
            using var reader = new EventLogReader(new EventLogQuery(sub.Channel, PathType.LogName, xpath));
            while (read < _maxPerPoll)
            {
                using var record = reader.ReadEvent(TimeSpan.FromMilliseconds(100));
                if (record is null)
                {
                    break;
                }

                read++;
                if (record.RecordId is { } rid && rid > maxRecord)
                {
                    maxRecord = rid;
                }

                Emit(context, record.ToXml());
            }
        }
        catch (Exception ex) when (ex is EventLogNotFoundException or UnauthorizedAccessException)
        {
            throw new SourceUnavailableException($"Channel {sub.Channel} cannot be read ({ex.GetType().Name}).", ex);
        }

        if (maxRecord > checkpoint)
        {
            var saved = context.Checkpoints.Save(key, maxRecord);
            if (saved.IsFailure)
            {
                throw new InvalidOperationException($"Saving the checkpoint failed: {saved.Error.Code}.");
            }
        }

        return read;
    }

    private static void Emit(ITelemetryContext context, string xml)
    {
        // A record that cannot be parsed, or a recognised event with missing fields, is never guessed at or dropped
        // silently: it is reported as an UnreadableRecord gap of one.
        if (!EventLogXmlParser.TryParse(xml, out var record, out _) || record is null)
        {
            EmitUnreadable(context);
            return;
        }

        var mapped = EventLogMapper.Map(record);
        if (mapped.Draft is not null)
        {
            context.Emit(mapped.Draft);
        }
        else if (mapped.Recognised)
        {
            EmitUnreadable(context);
        }
    }

    private static void EmitUnreadable(ITelemetryContext context)
    {
        var now = context.Time.GetUtcNow();
        context.Emit(new TelemetryDraft
        {
            DedupKey = $"eventlog-unreadable:{Guid.NewGuid():N}",
            SourceTimeUtc = now,
            TimeBasis = TimeBasis.Observed,
            Payload = new CollectionGapPayload
            {
                Reason = CollectionGapReason.UnreadableRecord,
                AffectedCollectorId = context.CollectorId,
                MissingCount = 1,
                GapStartUtc = now,
                GapEndUtc = now,
            },
        });
    }

    private static void Initialise(ITelemetryContext context, EventLogSubscription sub)
    {
        var key = CheckpointKey(sub.Channel);
        var loaded = context.Checkpoints.Load(key);
        if (loaded.IsFailure)
        {
            throw new InvalidOperationException($"Reading the checkpoint failed: {loaded.Error.Code}.");
        }

        var (oldest, latest) = ReadBounds(sub.Channel);
        var now = context.Time.GetUtcNow();
        if (loaded.Value is not { } checkpoint)
        {
            Save(context, key, latest);
            return;
        }

        if (latest < checkpoint)
        {
            EmitGap(context, now, null);
            Save(context, key, latest);
        }
        else if (oldest > checkpoint + 1 && latest > checkpoint)
        {
            // Records after the checkpoint were overwritten. The count is an upper bound: it includes records MATTER does not read.
            EmitGap(context, now, oldest - checkpoint - 1);
            Save(context, key, oldest - 1);
        }
    }

    private static void Save(ITelemetryContext context, string key, long value)
    {
        var saved = context.Checkpoints.Save(key, value);
        if (saved.IsFailure)
        {
            throw new InvalidOperationException($"Saving the checkpoint failed: {saved.Error.Code}.");
        }
    }

    private static void EmitGap(ITelemetryContext context, DateTimeOffset now, long? missing)
    {
        context.Emit(new TelemetryDraft
        {
            DedupKey = $"eventlog-reset:{Guid.NewGuid():N}",
            SourceTimeUtc = now,
            TimeBasis = TimeBasis.Observed,
            Payload = new CollectionGapPayload
            {
                Reason = CollectionGapReason.SourceLogReset,
                AffectedCollectorId = context.CollectorId,
                MissingCount = missing,
                GapStartUtc = null,
                GapEndUtc = now,
            },
        });
    }

    private static (long Oldest, long Latest) ReadBounds(string channel)
    {
        try
        {
            long oldest = 0;
            long latest = 0;
            using (var forward = new EventLogReader(new EventLogQuery(channel, PathType.LogName, "*")))
            using (var first = forward.ReadEvent(TimeSpan.FromSeconds(2)))
            {
                oldest = first?.RecordId ?? 0;
            }

            using (var backward = new EventLogReader(new EventLogQuery(channel, PathType.LogName, "*") { ReverseDirection = true }))
            using (var last = backward.ReadEvent(TimeSpan.FromSeconds(2)))
            {
                latest = last?.RecordId ?? 0;
            }

            return (oldest, latest);
        }
        catch (Exception ex) when (ex is EventLogNotFoundException or UnauthorizedAccessException)
        {
            throw new SourceUnavailableException($"Channel {channel} cannot be read ({ex.GetType().Name}).", ex);
        }
    }

    private static SourceCapability ProbeChannel(string channel)
    {
        try
        {
            using var reader = new EventLogReader(new EventLogQuery(channel, PathType.LogName, "*"));
            using var first = reader.ReadEvent(TimeSpan.FromMilliseconds(500));
            return new SourceCapability(channel, SourceAvailability.Available, "readable");
        }
        catch (EventLogNotFoundException)
        {
            return new SourceCapability(channel, SourceAvailability.NotFound, "channel does not exist");
        }
        catch (UnauthorizedAccessException)
        {
            return new SourceCapability(channel, SourceAvailability.AccessDenied, "access denied; reading this channel needs a privileged account");
        }
        catch (EventLogException ex)
        {
            return new SourceCapability(channel, SourceAvailability.Error, ex.GetType().Name);
        }
    }
}
