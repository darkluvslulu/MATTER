using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.Versioning;
using Matter.Contracts;
using Xunit;

namespace Matter.Telemetry.Windows.Tests;

/// <summary>
/// Real Windows integration tests. They are skipped, with an explicit reason, on other operating systems. The log
/// writing test also skips when the account cannot create an event source (needs administrator).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsIntegrationTests
{
    public static bool IsWindows => OperatingSystem.IsWindows();

    private sealed class Capture : ITelemetryIngress
    {
        public List<TelemetryEvent> Events { get; } = [];

        public double Pressure => 0;

        public bool TryEnqueue(TelemetryEvent telemetryEvent, TelemetryPriority priority)
        {
            Events.Add(telemetryEvent);
            return true;
        }
    }

    private static CollectorContext Context(CollectorDescriptor d, Capture c, ICheckpointStore? store = null)
        => new(d, Guid.NewGuid(), c, TimeProvider.System, store ?? new InMemoryCheckpointStore());

    [Fact(Skip = "Requires Windows: uses Toolhelp, the Windows Event Log or Windows processes.", SkipUnless = nameof(IsWindows))]
    public void Toolhelp_reports_a_child_process_with_the_correct_parent_start_time_and_path()
    {
        using var child = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 6 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            var snapshot = new ToolhelpProcessEnumerator().Capture();
            var entry = Assert.Single(snapshot.Processes, p => p.ProcessId == child.Id);
            Assert.Equal(Environment.ProcessId, entry.ParentProcessId);
            Assert.True(Math.Abs((entry.StartTimeUtc - child.StartTime.ToUniversalTime()).TotalSeconds) < 2);
            Assert.EndsWith("cmd.exe", entry.ImagePath, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(snapshot.Processes, p => p.ProcessId == Environment.ProcessId);
        }
        finally
        {
            child.Kill(entireProcessTree: true);
        }
    }

    [Fact(Skip = "Requires Windows: uses Toolhelp, the Windows Event Log or Windows processes.", SkipUnless = nameof(IsWindows))]
    public void Snapshot_collector_observes_a_real_process_start_and_exit_with_ancestry()
    {
        var collector = new ProcessSnapshotCollector(new ToolhelpProcessEnumerator());
        var capture = new Capture();
        var ctx = Context(collector.Descriptor, capture);
        collector.Poll(ctx);

        using var child = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false })!;
        collector.Poll(ctx);
        var started = capture.Events.Where(e => e.Subject?.ProcessId == child.Id).Select(e => e.Payload).OfType<ProcessStartedPayload>().Single();
        Assert.Equal(Environment.ProcessId, started.Parent?.ProcessId);

        child.Kill(entireProcessTree: true);
        child.WaitForExit();
        collector.Poll(ctx);
        Assert.Contains(capture.Events, e => e.Subject?.ProcessId == child.Id && e.Payload is ProcessExitedPayload);
        Assert.All(capture.Events, e => Assert.True(TelemetryEventValidator.Validate(e, DateTimeOffset.UtcNow, null).IsValid));
    }

    [Fact(Skip = "Requires Windows: uses Toolhelp, the Windows Event Log or Windows processes.", SkipUnless = nameof(IsWindows))]
    public void Probe_distinguishes_available_missing_and_denied_channels()
    {
        var results = WindowsEventLogCollector.Probe(["Application", "Matter-Does-Not-Exist/Operational"]).ToDictionary(r => r.Channel);
        Assert.Equal(SourceAvailability.Available, results["Application"].Availability);
        Assert.Equal(SourceAvailability.NotFound, results["Matter-Does-Not-Exist/Operational"].Availability);

        var security = WindowsEventLogCollector.Probe(["Security"]).Single();
        Assert.True(security.Availability is SourceAvailability.Available or SourceAvailability.AccessDenied, security.Detail);
    }

    [Fact(Skip = "Requires Windows: uses Toolhelp, the Windows Event Log or Windows processes.", SkipUnless = nameof(IsWindows))]
    public void Missing_channel_makes_the_collector_report_the_source_unavailable()
    {
        var collector = new WindowsEventLogCollector([new EventLogSubscription("Matter-Does-Not-Exist/Operational", [1])]);
        var store = new InMemoryCheckpointStore();
        store.Save(WindowsEventLogCollector.CheckpointKey("Matter-Does-Not-Exist/Operational"), 0);
        Assert.Throws<SourceUnavailableException>(() => collector.PollOnce(Context(collector.Descriptor, new Capture(), store), collector.SubscriptionsForTest[0]));
    }

    [Fact(Skip = "Requires Windows: uses Toolhelp, the Windows Event Log or Windows processes.", SkipUnless = nameof(IsWindows))]
    public void Reads_real_event_log_records_and_advances_the_checkpoint()
    {
        const string log = "MatterTelemetryTest";
        const string source = "MatterTelemetryTestSource";
        try
        {
            if (!System.Diagnostics.EventLog.SourceExists(source))
            {
                System.Diagnostics.EventLog.CreateEventSource(source, log);
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating an event source needs administrator rights: " + ex.GetType().Name);
            return;
        }

        try
        {
            using (var writer = new System.Diagnostics.EventLog(log) { Source = source })
            {
                for (var i = 0; i < 3; i++)
                {
                    writer.WriteEntry($"integration test {i}", EventLogEntryType.Information, 7045);
                }
            }

            var sub = new EventLogSubscription(log, [7045]);
            var collector = new WindowsEventLogCollector([sub]);
            var store = new InMemoryCheckpointStore();
            store.Save(WindowsEventLogCollector.CheckpointKey(log), 0);
            var capture = new Capture();
            var ctx = Context(collector.Descriptor, capture, store);

            Assert.Equal(3, collector.PollOnce(ctx, sub));
            Assert.True(store.Load(WindowsEventLogCollector.CheckpointKey(log)).Value > 0);
            Assert.Equal(0, collector.PollOnce(ctx, sub));

            // The provider is not "Service Control Manager", so these look-alike records must not be mapped.
            Assert.Empty(capture.Events);
        }
        finally
        {
            System.Diagnostics.EventLog.DeleteEventSource(source);
            System.Diagnostics.EventLog.Delete(log);
        }
    }
}
