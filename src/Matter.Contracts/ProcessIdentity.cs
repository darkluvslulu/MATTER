using System;

namespace Matter.Contracts;

/// <summary>
/// Identifies one run of a process. A process id alone is reused by the operating system, so identity is the id
/// plus the start time. Two values are the same process only if both match.
/// </summary>
public sealed record ProcessIdentity
{
    public required int ProcessId { get; init; }

    public required DateTimeOffset StartTimeUtc { get; init; }
}
