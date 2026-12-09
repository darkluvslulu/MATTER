using System;
using System.Collections.Generic;

namespace Matter.Telemetry;

/// <summary>A Windows Event Log record reduced to plain data, so mapping is testable without Windows.</summary>
public sealed record EventLogRecordData
{
    public required string Channel { get; init; }

    public required string Provider { get; init; }

    public required int EventId { get; init; }

    public required long RecordId { get; init; }

    public required DateTimeOffset TimeCreatedUtc { get; init; }

    /// <summary>Named EventData fields. Mapping is by field name, never by position.</summary>
    public required IReadOnlyDictionary<string, string> Data { get; init; }
}
