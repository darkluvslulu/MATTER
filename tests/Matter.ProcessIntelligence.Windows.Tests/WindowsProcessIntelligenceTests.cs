using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using Matter.Contracts;
using Matter.ProcessIntelligence;
using Matter.Telemetry;
using Matter.Telemetry.Windows;
using Xunit;

namespace Matter.ProcessIntelligence.Windows.Tests;

/// <summary>Real Windows integration tests. Skipped, with an explicit reason, on other operating systems.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProcessIntelligenceTests
{
    private const string SkipReason = "Requires Windows: uses process handles, tokens and Authenticode.";

    public static bool IsWindows => OperatingSystem.IsWindows();

    private static ProcessIdentity Self()
    {
        using var me = Process.GetCurrentProcess();
        return new ProcessIdentity { ProcessId = me.Id, StartTimeUtc = new DateTimeOffset(me.StartTime.ToUniversalTime(), TimeSpan.Zero) };
    }

    private static bool SameInstant(DateTimeOffset a, DateTimeOffset b) => Math.Abs((a - b).TotalMilliseconds) < 50;

    [Fact(Skip = SkipReason, SkipUnless = nameof(IsWindows))]
    public void Own_process_is_inspected_with_path_sid_and_integrity()
    {
        var snapshot = new ToolhelpProcessEnumerator().Capture();
        var exact = snapshot.Processes.Single(p => p.ProcessId == Environment.ProcessId);
        var identity = new ProcessIdentity { ProcessId = exact.ProcessId, StartTimeUtc = exact.StartTimeUtc };

        var probe = new WindowsProcessInspector().Probe(identity);
        Assert.Equal(MetadataState.Available, probe.State);
        Assert.NotNull(probe.ImagePath);
        Assert.Equal(MetadataState.Available, probe.Security!.State);
        Assert.StartsWith("S-1-5-", probe.Security.UserSid, StringComparison.Ordinal);
        Assert.True(probe.Security.Integrity >= IntegrityLevel.Low);
        Assert.NotNull(probe.Security.IsElevated);
    }

    [Fact(Skip = SkipReason, SkipUnless = nameof(IsWindows))]
    public void A_wrong_start_time_is_reported_as_identity_mismatch_and_nothing_else()
    {
        var self = Self();
        var forged = new ProcessIdentity { ProcessId = self.ProcessId, StartTimeUtc = self.StartTimeUtc.AddHours(-3) };
        var probe = new WindowsProcessInspector().Probe(forged);
        Assert.Equal(MetadataState.IdentityMismatch, probe.State);
        Assert.Null(probe.ImagePath);
        Assert.Null(probe.Security);
    }

    [Fact(Skip = SkipReason, SkipUnless = nameof(IsWindows))]
    public void An_exited_process_is_reported_as_exited()
    {
        var info = new ProcessStartInfo("cmd.exe", "/c exit 0") { CreateNoWindow = true, UseShellExecute = false };
        using var child = Process.Start(info)!;
        var identity = new ProcessIdentity { ProcessId = child.Id, StartTimeUtc = new DateTimeOffset(child.StartTime.ToUniversalTime(), TimeSpan.Zero) };
        child.WaitForExit();
        var probe = new WindowsProcessInspector().Probe(identity);
        Assert.True(probe.State is MetadataState.ProcessExited or MetadataState.IdentityMismatch, probe.State.ToString());
    }

    [Fact(Skip = SkipReason, SkipUnless = nameof(IsWindows))]
    public void A_protected_or_other_account_process_is_reported_as_access_denied_or_readable_never_an_exception()
    {
        var snapshot = new ToolhelpProcessEnumerator().Capture();
        var inspector = new WindowsProcessInspector();
        foreach (var p in snapshot.Processes.Take(200))
        {
            var probe = inspector.Probe(new ProcessIdentity { ProcessId = p.ProcessId, StartTimeUtc = p.StartTimeUtc });
            Assert.True(
                probe.State is MetadataState.Available or MetadataState.AccessDenied or MetadataState.ProcessExited or MetadataState.IdentityMismatch,
                $"pid {p.ProcessId}: {probe.State}");
        }
    }

    [Fact(Skip = SkipReason, SkipUnless = nameof(IsWindows))]
    public void Embedded_signature_reading_does_not_throw_for_signed_and_unsigned_files()
    {
        var reader = new EmbeddedSignatureReader();
        var system = Path.Combine(Environment.SystemDirectory, "kernel32.dll");
        var a = reader.Read(system, CancellationToken.None);
        Assert.Equal(MetadataState.Available, a.State);
        Assert.True(a.Kind is SignatureKind.NoEmbeddedSignature or SignatureKind.EmbeddedUnverified);

        var temp = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(temp, [1, 2, 3]);
            Assert.Equal(SignatureKind.NoEmbeddedSignature, reader.Read(temp, CancellationToken.None).Kind);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    [Fact(Skip = SkipReason, SkipUnless = nameof(IsWindows))]
    public void A_real_child_process_is_linked_to_this_process_through_the_whole_chain()
    {
        var engine = new ProcessIntelligenceEngine();
        var ingress = new EngineIngress(engine);
        var enumerator = new ToolhelpProcessEnumerator();
        var collector = new ProcessSnapshotCollector(enumerator, new ProcessSnapshotOptions { EmitBaseline = true });
        var context = new CollectorContext(collector.Descriptor, Guid.NewGuid(), ingress, TimeProvider.System, new InMemoryCheckpointStore());
        collector.Poll(context);

        using var child = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 8 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            collector.Poll(context);
            var view = engine.FindByProcessId(child.Id);
            Assert.NotNull(view);
            Assert.True(SameInstant(view.Identity.StartTimeUtc, child.StartTime.ToUniversalTime()));
            Assert.Equal(ParentResolution.Resolved, view.ParentResolution);
            Assert.Equal(Environment.ProcessId, view.Parent!.ProcessId);
            Assert.EndsWith("cmd.exe", view.ImagePath, StringComparison.OrdinalIgnoreCase);

            var ctx = new RelationshipDescriber().Describe(engine, view.Identity)!;
            Assert.Equal(ProcessRole.ScriptInterpreter, ctx.Role);
            Assert.Equal(ImageLocationClass.SystemDirectory, ctx.Location);
        }
        finally
        {
            child.Kill(entireProcessTree: true);
            child.WaitForExit();
        }

        collector.Poll(context);
        Assert.False(engine.FindByProcessId(child.Id)!.IsRunning);
    }

    private sealed class EngineIngress(ProcessIntelligenceEngine engine) : ITelemetryIngress
    {
        public double Pressure => 0;

        public bool TryEnqueue(TelemetryEvent telemetryEvent, TelemetryPriority priority)
        {
            engine.Apply(new ProcessedTelemetry { Event = telemetryEvent, ProcessedAtUtc = DateTimeOffset.UtcNow });
            return true;
        }
    }
}
