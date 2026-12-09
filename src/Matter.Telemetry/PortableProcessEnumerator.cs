using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;

namespace Matter.Telemetry;

/// <summary>
/// Cross-platform enumerator on System.Diagnostics.Process. It cannot report parent process ids or image paths, so
/// ancestry is unavailable; the Windows project provides a richer enumerator. Processes whose start time cannot be
/// read are counted as unreadable and omitted, never invented.
/// </summary>
public sealed class PortableProcessEnumerator : IProcessEnumerator
{
    public ProcessSnapshot Capture()
    {
        var list = new List<ProcessSnapshotEntry>();
        var unreadable = 0;
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    list.Add(new ProcessSnapshotEntry(p.Id, new DateTimeOffset(p.StartTime.ToUniversalTime(), TimeSpan.Zero), null, null));
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
                {
                    // Access denied, or the process exited while being read. Counted below and reported to the caller.
                    unreadable++;
                }
            }
        }

        return new ProcessSnapshot(list, unreadable);
    }
}
