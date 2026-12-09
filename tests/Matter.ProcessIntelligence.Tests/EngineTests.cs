using System;
using System.Linq;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.ProcessIntelligence;
using Xunit;

namespace Matter.ProcessIntelligence.Tests;

public sealed class EngineIdentityTests
{
    private static readonly int[] SystemPids = [4, 5, 6];

    private static ProcessIntelligenceEngine Engine(ProcessIntelligenceOptions? o = null, TimeProvider? time = null, IEnrichmentScheduler? s = null) => new(o, time, s);

    [Fact]
    public void Child_is_linked_to_its_parent_and_listed_among_its_children()
    {
        var e = Engine();
        e.Apply(T.Start(10, 0, 1, @"C:\Windows\explorer.exe"));
        e.Apply(T.Start(20, 5, 10, @"C:\app.exe"));

        var child = e.TryGet(T.Id(20, 5))!;
        Assert.Equal(ParentResolution.Resolved, child.ParentResolution);
        Assert.Equal(T.Id(10, 0), child.Parent);
        Assert.Equal(T.Id(20, 5), Assert.Single(e.GetChildren(T.Id(10, 0))).Identity);
    }

    [Fact]
    public void A_reused_parent_id_is_not_mistaken_for_the_real_parent()
    {
        var e = Engine();
        e.Apply(T.Start(10, 0));                 // original pid 10
        e.Apply(T.Start(20, 100, 10));           // child of the original (start 100)
        e.Apply(T.Exit(10, 0, 110));
        e.Apply(T.Start(10, 200));               // pid 10 reused by an unrelated process
        e.Apply(T.Start(30, 150, 10));           // started at 150, before the reuse, so its parent is gone

        var late = e.TryGet(T.Id(30, 150))!;
        Assert.Equal(ParentResolution.PidReused, late.ParentResolution);
        Assert.Null(late.Parent);
        Assert.Empty(e.GetChildren(T.Id(10, 200)));
        Assert.Equal(T.Id(10, 0), e.TryGet(T.Id(20, 100))!.Parent);
    }

    [Fact]
    public void A_child_started_after_id_reuse_links_to_the_new_holder()
    {
        var e = Engine();
        e.Apply(T.Start(10, 0));
        e.Apply(T.Exit(10, 0, 50));
        e.Apply(T.Start(10, 100));
        e.Apply(T.Start(20, 120, 10));
        Assert.Equal(T.Id(10, 100), e.TryGet(T.Id(20, 120))!.Parent);
    }

    [Fact]
    public void A_parent_that_exited_before_the_child_existed_cannot_be_its_parent()
    {
        var e = Engine();
        e.Apply(T.Start(10, 0));
        e.Apply(T.Exit(10, 0, 50));
        e.Apply(T.Start(20, 100, 10));
        Assert.Equal(ParentResolution.NotObserved, e.TryGet(T.Id(20, 100))!.ParentResolution);
    }

    [Fact]
    public void A_new_process_with_a_taken_id_infers_the_old_one_exited()
    {
        var e = Engine();
        e.Apply(T.Start(10, 0));
        e.Apply(T.Start(10, 100)); // exit of the first was never reported
        var old = e.TryGet(T.Id(10, 0))!;
        Assert.Equal(ExitKind.Inferred, old.Exit);
        Assert.Equal(T.At(100), old.ExitedAtUtc);
        Assert.True(e.TryGet(T.Id(10, 100))!.IsRunning);
        Assert.Equal(T.Id(10, 100), e.FindByProcessId(10)!.Identity);
        Assert.Equal(1, e.GetDiagnostics().InferredExits);
    }

    [Fact]
    public void An_older_process_arriving_late_does_not_displace_the_newer_holder()
    {
        var e = Engine();
        e.Apply(T.Start(10, 100));
        e.Apply(T.Start(10, 0));
        Assert.Equal(T.Id(10, 100), e.FindByProcessId(10)!.Identity);
        Assert.Equal(ExitKind.Inferred, e.TryGet(T.Id(10, 0))!.Exit);
        Assert.True(e.TryGet(T.Id(10, 100))!.IsRunning);
    }

    [Fact]
    public void Duplicate_start_events_are_idempotent()
    {
        var e = Engine();
        for (var n = 0; n < 5; n++)
        {
            e.Apply(T.Start(10, 0, 1, @"C:\a.exe"));
        }

        var d = e.GetDiagnostics();
        Assert.Equal(1, d.TrackedRunning);
        Assert.Equal(1, d.StartsApplied);
        Assert.Equal(4, d.DuplicateEvents);
    }

    [Fact]
    public void An_exit_that_arrives_before_the_start_is_applied_when_the_start_arrives()
    {
        var e = Engine();
        e.Apply(T.Exit(10, 0, 30));
        Assert.Null(e.TryGet(T.Id(10, 0)));
        e.Apply(T.Start(10, 0));
        var v = e.TryGet(T.Id(10, 0))!;
        Assert.Equal(ExitKind.Observed, v.Exit);
        Assert.Equal(T.At(30), v.ExitedAtUtc);
        Assert.Equal(1, e.GetDiagnostics().ExitsBeforeStart);
        Assert.Equal(0, e.GetDiagnostics().TrackedRunning);
    }

    [Fact]
    public void A_late_parent_start_links_children_that_arrived_first()
    {
        var e = Engine();
        e.Apply(T.Start(20, 50, 10));
        Assert.Equal(ParentResolution.NotObserved, e.TryGet(T.Id(20, 50))!.ParentResolution);
        e.Apply(T.Start(10, 0));
        var child = e.TryGet(T.Id(20, 50))!;
        Assert.Equal(ParentResolution.Resolved, child.ParentResolution);
        Assert.Equal(T.Id(10, 0), child.Parent);
        Assert.Equal(1, e.GetDiagnostics().LateParentLinks);
        Assert.Equal(0, e.GetDiagnostics().WaitingChildren);
        Assert.Equal(0, e.GetDiagnostics().ParentsNotObserved);
    }

    [Fact]
    public void A_late_process_that_started_after_the_child_does_not_become_its_parent()
    {
        var e = Engine();
        e.Apply(T.Start(20, 50, 10));
        e.Apply(T.Start(10, 90));
        Assert.Equal(ParentResolution.NotObserved, e.TryGet(T.Id(20, 50))!.ParentResolution);
    }

    [Fact]
    public void A_real_exit_report_replaces_an_inferred_exit()
    {
        var e = Engine();
        e.Apply(T.Start(10, 0));
        e.Apply(T.Start(10, 100));
        e.Apply(T.Exit(10, 0, 40));
        var v = e.TryGet(T.Id(10, 0))!;
        Assert.Equal(ExitKind.Observed, v.Exit);
        Assert.Equal(T.At(40), v.ExitedAtUtc);
    }

    [Fact]
    public void System_processes_and_self_parents_report_no_parent()
    {
        var e = Engine();
        e.Apply(T.Start(4, 0, 0));
        e.Apply(T.Start(5, 0, 5));
        e.Apply(T.Start(6, 0));
        Assert.All(SystemPids, pid => Assert.Equal(ParentResolution.NoParentReported, e.TryGet(T.Id(pid, 0))!.ParentResolution));
    }

    [Fact]
    public void Events_without_a_subject_are_counted_not_applied()
    {
        var e = Engine();
        e.Apply(T.NoSubject(new ProcessStartedPayload()));
        e.Apply(T.NoSubject(new ProcessExitedPayload()));
        e.Apply(T.NoSubject(T.Meta()));
        Assert.Equal(3, e.GetDiagnostics().RejectedMissingSubject);
        Assert.Equal(0, e.GetDiagnostics().TrackedRunning);
    }

    [Fact]
    public void Other_telemetry_is_ignored()
    {
        var e = Engine();
        e.Apply(T.NoSubject(new LogonPayload { Outcome = LogonOutcome.Succeeded, LogonType = 2 }));
        Assert.Equal(0, e.GetDiagnostics().EventsApplied);
        Assert.Equal(0, e.GetDiagnostics().RejectedMissingSubject);
    }
}

public sealed class EngineAncestryTests
{
    [Fact]
    public void Ancestry_walks_to_the_root_and_reports_why_it_stops()
    {
        var e = new ProcessIntelligenceEngine();
        e.Apply(T.Start(4, 0));
        e.Apply(T.Start(10, 1, 4));
        e.Apply(T.Start(20, 2, 10));
        var a = e.GetAncestry(T.Id(20, 2))!;
        Assert.Equal([20, 10, 4], a.Chain.Select(v => v.Identity.ProcessId));
        Assert.Equal(AncestryEnd.Root, a.End);
    }

    [Fact]
    public void Ancestry_of_an_orphan_ends_with_parent_not_observed()
    {
        var e = new ProcessIntelligenceEngine();
        e.Apply(T.Start(20, 2, 99));
        Assert.Equal(AncestryEnd.ParentNotObserved, e.GetAncestry(T.Id(20, 2))!.End);
    }

    [Fact]
    public void Ancestry_of_an_unknown_process_is_null()
    {
        Assert.Null(new ProcessIntelligenceEngine().GetAncestry(T.Id(1, 1)));
    }

    [Fact]
    public void Ancestry_is_limited_in_depth()
    {
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { MaxAncestryDepth = 5 });
        e.Apply(T.Start(1, 0));
        for (var n = 2; n <= 50; n++)
        {
            e.Apply(T.Start(n, n, n - 1));
        }

        var a = e.GetAncestry(T.Id(50, 50))!;
        Assert.Equal(5, a.Chain.Count);
        Assert.Equal(AncestryEnd.DepthLimit, a.End);
    }

    [Fact]
    public void A_cycle_created_by_identical_start_times_is_detected_not_followed()
    {
        var e = new ProcessIntelligenceEngine();
        e.Apply(T.Start(1, 0, 2));
        e.Apply(T.Start(2, 0, 1));
        var a = e.GetAncestry(T.Id(1, 0))!;
        Assert.Equal(AncestryEnd.CycleDetected, a.End);
        Assert.Equal(2, a.Chain.Count);
    }

    [Fact]
    public void An_evicted_ancestor_ends_the_chain_with_ancestor_not_retained()
    {
        var time = new ManualTimeProvider();
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { MaxExitedProcesses = 1 }, time);
        e.Apply(T.Start(1, 0));
        e.Apply(T.Start(2, 1, 1));
        e.Apply(T.Exit(1, 0, 10));
        e.Apply(T.Start(3, 20));
        e.Apply(T.Exit(3, 20, 30)); // second exited process evicts the first
        Assert.Null(e.TryGet(T.Id(1, 0)));
        Assert.Equal(AncestryEnd.AncestorNotRetained, e.GetAncestry(T.Id(2, 1))!.End);
    }
}

public sealed class EngineBoundsTests
{
    [Fact]
    public void Running_processes_beyond_the_limit_are_counted_not_tracked()
    {
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { MaxTrackedProcesses = 10 });
        for (var n = 1; n <= 25; n++)
        {
            e.Apply(T.Start(n, n));
        }

        var d = e.GetDiagnostics();
        Assert.Equal(10, d.TrackedRunning);
        Assert.Equal(15, d.DroppedProcessLimit);
        Assert.Null(e.TryGet(T.Id(25, 25)));
    }

    [Fact]
    public void Exited_history_is_bounded_by_count_and_evicts_oldest_first()
    {
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { MaxExitedProcesses = 5 });
        for (var n = 1; n <= 20; n++)
        {
            e.Apply(T.Start(n, n));
            e.Apply(T.Exit(n, n, n + 1));
        }

        var d = e.GetDiagnostics();
        Assert.Equal(5, d.TrackedExited);
        Assert.Equal(15, d.ExitedEvicted);
        Assert.Null(e.TryGet(T.Id(1, 1)));
        Assert.NotNull(e.TryGet(T.Id(20, 20)));
    }

    [Fact]
    public void Exited_history_expires_with_time()
    {
        var time = new ManualTimeProvider();
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { ExitedRetention = TimeSpan.FromMinutes(10) }, time);
        e.Apply(T.Start(1, 0));
        e.Apply(T.Exit(1, 0, 5));
        time.Advance(TimeSpan.FromMinutes(9));
        e.Apply(T.Start(2, 600));
        Assert.NotNull(e.TryGet(T.Id(1, 0)));
        time.Advance(TimeSpan.FromMinutes(2));
        e.Apply(T.Start(3, 700));
        Assert.Null(e.TryGet(T.Id(1, 0)));
    }

    [Fact]
    public void A_parent_with_a_flood_of_children_keeps_a_bounded_child_list()
    {
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { MaxChildrenPerProcess = 8 });
        e.Apply(T.Start(1, 0));
        for (var n = 2; n <= 100; n++)
        {
            e.Apply(T.Start(n, n, 1));
        }

        Assert.Equal(8, e.GetChildren(T.Id(1, 0)).Count);
        Assert.Equal(91, e.TryGet(T.Id(1, 0))!.DroppedChildLinks);
        Assert.Equal(91, e.GetDiagnostics().DroppedChildLinks);
    }

    [Fact]
    public void Waiting_children_are_bounded()
    {
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { MaxWaitingChildren = 5 });
        for (var n = 100; n < 150; n++)
        {
            e.Apply(T.Start(n, n, 9999));
        }

        var d = e.GetDiagnostics();
        Assert.Equal(5, d.WaitingChildren);
        Assert.Equal(45, d.WaitingChildrenEvicted);
    }

    [Fact]
    public void Pending_exits_are_bounded()
    {
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { MaxPendingExits = 5 });
        for (var n = 1; n <= 30; n++)
        {
            e.Apply(T.Exit(n, n, n));
        }

        var d = e.GetDiagnostics();
        Assert.Equal(5, d.PendingExits);
        Assert.Equal(25, d.PendingExitsEvicted);
    }

    [Fact]
    public void Image_conflicts_per_process_are_bounded()
    {
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { MaxImageConflictsPerProcess = 2 });
        e.Apply(T.Start(1, 0, null, @"C:\a.exe"));
        for (var n = 0; n < 10; n++)
        {
            e.Apply(T.Enriched(1, 0, T.Meta(path: $@"C:\other{n}.exe"), n));
        }

        Assert.Equal(2, e.TryGet(T.Id(1, 0))!.ImageConflicts.Count);
        Assert.Equal(10, e.GetDiagnostics().ImageConflicts);
    }

    [Fact]
    public void A_high_volume_churn_stays_within_every_bound_and_accounts_for_everything()
    {
        var o = new ProcessIntelligenceOptions { MaxTrackedProcesses = 500, MaxExitedProcesses = 300, MaxWaitingChildren = 200, MaxPendingExits = 100 };
        var e = new ProcessIntelligenceEngine(o);
        const int total = 200_000;
        var sent = 0;
        for (var n = 1; n <= total; n++)
        {
            var pid = 4 + (n % 700) * 4; // heavy id reuse
            e.Apply(T.Start(pid, n, 4 + ((n + 1) % 700) * 4));
            sent++;
            if (n % 3 != 0)
            {
                e.Apply(T.Exit(pid, n, n));
                sent++;
            }
        }

        var d = e.GetDiagnostics();
        Assert.True(d.TrackedRunning <= o.MaxTrackedProcesses);
        Assert.True(d.TrackedExited <= o.MaxExitedProcesses);
        Assert.True(d.WaitingChildren <= o.MaxWaitingChildren);
        Assert.True(d.PendingExits <= o.MaxPendingExits);
        Assert.Equal(sent, d.EventsApplied);
        Assert.Equal(total, d.StartsApplied);
    }

    [Fact]
    public async Task Concurrent_application_keeps_the_table_consistent()
    {
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { MaxTrackedProcesses = 100_000, MaxExitedProcesses = 100_000 });
        var tasks = Enumerable.Range(0, 8).Select(w => Task.Run(() =>
        {
            for (var n = 0; n < 2000; n++)
            {
                var pid = 1000 + w * 10_000 + n;
                e.Apply(T.Start(pid, n, 1000 + w * 10_000));
                if (n % 2 == 0)
                {
                    e.Apply(T.Exit(pid, n, n + 1));
                }
            }
        }));
        await Task.WhenAll(tasks);
        var d = e.GetDiagnostics();
        Assert.Equal(16_000, d.StartsApplied);
        Assert.Equal(8000, d.TrackedRunning);
        Assert.Equal(8000, d.TrackedExited);
    }
}

public sealed class EngineEnrichmentTests
{
    [Fact]
    public void Enrichment_attaches_metadata_and_marks_completion()
    {
        var e = new ProcessIntelligenceEngine();
        e.Apply(T.Start(1, 0, null, @"C:\a.exe"));
        e.Apply(T.Enriched(1, 0, T.Meta(@"C:\a.exe", T.Hash('A'), "S-1-5-18", IntegrityLevel.System)));
        var v = e.TryGet(T.Id(1, 0))!;
        Assert.Equal(EnrichmentStatus.Completed, v.Enrichment);
        Assert.Equal(IntegrityLevel.System, v.Metadata!.Security.Integrity);
        Assert.Empty(v.ImageConflicts);
    }

    [Fact]
    public void Enrichment_for_an_unseen_process_creates_a_marked_entry_that_a_later_start_completes()
    {
        var e = new ProcessIntelligenceEngine();
        e.Apply(T.Enriched(7, 0, T.Meta(@"C:\a.exe")));
        Assert.Equal(ProcessOrigin.FirstSeenViaEnrichment, e.TryGet(T.Id(7, 0))!.Origin);
        e.Apply(T.Start(1, 0));
        e.Apply(T.Start(7, 0, 1, @"C:\a.exe"));
        var v = e.TryGet(T.Id(7, 0))!;
        Assert.Equal(ProcessOrigin.Discovered, v.Origin);
        Assert.Equal(T.Id(1, 0), v.Parent);
        Assert.NotNull(v.Metadata);
    }

    [Fact]
    public void A_differing_image_path_for_the_same_identity_is_recorded_as_a_conflict()
    {
        var e = new ProcessIntelligenceEngine();
        e.Apply(T.Start(1, 0, null, @"C:\Windows\System32\a.exe"));
        e.Apply(T.Enriched(1, 0, T.Meta(@"C:\Users\x\AppData\a.exe")));
        var c = Assert.Single(e.TryGet(T.Id(1, 0))!.ImageConflicts);
        Assert.Equal(ImageConflictKind.PathDiffers, c.Kind);
    }

    [Fact]
    public void Path_comparison_ignores_case()
    {
        var e = new ProcessIntelligenceEngine();
        e.Apply(T.Start(1, 0, null, @"C:\Windows\System32\A.EXE"));
        e.Apply(T.Enriched(1, 0, T.Meta(@"c:\windows\system32\a.exe")));
        Assert.Empty(e.TryGet(T.Id(1, 0))!.ImageConflicts);
    }

    [Fact]
    public void A_differing_hash_for_the_same_identity_is_recorded_as_a_conflict()
    {
        var e = new ProcessIntelligenceEngine();
        e.Apply(T.Start(1, 0, null, @"C:\a.exe"));
        e.Apply(T.Enriched(1, 0, T.Meta(@"C:\a.exe", T.Hash('A'))));
        e.Apply(T.Enriched(1, 0, T.Meta(@"C:\a.exe", T.Hash('B'))));
        Assert.Equal(ImageConflictKind.HashDiffers, Assert.Single(e.TryGet(T.Id(1, 0))!.ImageConflicts).Kind);
    }

    [Fact]
    public void New_running_processes_are_scheduled_for_enrichment()
    {
        var s = new RecordingScheduler();
        var e = new ProcessIntelligenceEngine(scheduler: s);
        e.Apply(T.Start(1, 0, null, @"C:\a.exe"));
        e.Apply(T.Start(1, 0, null, @"C:\a.exe")); // duplicate must not schedule again
        Assert.Single(s.Requests);
        Assert.Equal(EnrichmentStatus.Scheduled, e.TryGet(T.Id(1, 0))!.Enrichment);
    }

    [Fact]
    public void A_refused_request_is_recorded_as_dropped()
    {
        var s = new RecordingScheduler { Accept = false };
        var e = new ProcessIntelligenceEngine(scheduler: s);
        e.Apply(T.Start(1, 0));
        Assert.Equal(EnrichmentStatus.Dropped, e.TryGet(T.Id(1, 0))!.Enrichment);
        Assert.Equal(1, e.GetDiagnostics().EnrichmentsDropped);
    }

    [Fact]
    public void Processes_already_exited_are_not_scheduled()
    {
        var s = new RecordingScheduler();
        var e = new ProcessIntelligenceEngine(scheduler: s);
        e.Apply(T.Exit(1, 0, 5));
        e.Apply(T.Start(1, 0));
        Assert.Empty(s.Requests);
    }

    [Fact]
    public void Baseline_enrichment_can_be_switched_off()
    {
        var s = new RecordingScheduler();
        var e = new ProcessIntelligenceEngine(new ProcessIntelligenceOptions { EnrichBaseline = false }, scheduler: s);
        e.Apply(T.Start(1, 0, null, null, baseline: true));
        e.Apply(T.Start(2, 5));
        Assert.Equal(T.Id(2, 5), Assert.Single(s.Requests).Id);
    }
}
