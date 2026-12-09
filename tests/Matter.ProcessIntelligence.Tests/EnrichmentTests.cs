using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Core;
using Matter.ProcessIntelligence;
using Matter.Telemetry;
using Xunit;

namespace Matter.ProcessIntelligence.Tests;

public sealed class FileHasherTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("matter-hash-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string File(string name, byte[] content)
    {
        var p = Path.Combine(_dir, name);
        System.IO.File.WriteAllBytes(p, content);
        return p;
    }

    [Fact]
    public void Hashes_a_file_with_sha256()
    {
        var p = File("a.bin", Encoding.ASCII.GetBytes("abc"));
        var r = new FileHasher().Hash(p, CancellationToken.None);
        Assert.Equal(MetadataState.Available, r.State);
        Assert.Equal("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD", r.Sha256);
        Assert.Equal(3, r.Length);
    }

    [Fact]
    public void Files_over_the_size_limit_are_skipped_not_read()
    {
        var p = File("big.bin", new byte[1000]);
        var h = new FileHasher(maxBytes: 100);
        var r = h.Hash(p, CancellationToken.None);
        Assert.Equal(MetadataState.Skipped, r.State);
        Assert.Null(r.Sha256);
        Assert.Equal(0, h.BytesHashed);
    }

    [Theory]
    [InlineData(@"\\server\share\a.exe")]
    [InlineData("//server/share/a.exe")]
    [InlineData("relative/a.exe")]
    [InlineData("")]
    public void Network_relative_and_empty_paths_are_never_opened(string path)
    {
        Assert.Equal(MetadataState.Skipped, new FileHasher().Hash(path, CancellationToken.None).State);
    }

    [Fact]
    public void A_missing_file_is_reported_as_not_found()
    {
        Assert.Equal(MetadataState.NotFound, new FileHasher().Hash(Path.Combine(_dir, "nope.exe"), CancellationToken.None).State);
    }

    [Fact]
    public void An_unchanged_file_is_served_from_the_cache_and_a_changed_file_is_rehashed()
    {
        var p = File("c.bin", [1, 2, 3]);
        var h = new FileHasher();
        var first = h.Hash(p, CancellationToken.None);
        var second = h.Hash(p, CancellationToken.None);
        Assert.Equal(first.Sha256, second.Sha256);
        Assert.Equal(1, h.CacheHits);

        System.IO.File.WriteAllBytes(p, [9, 9, 9, 9]);
        var third = h.Hash(p, CancellationToken.None);
        Assert.NotEqual(first.Sha256, third.Sha256);
        Assert.Equal(1, h.CacheHits);
    }

    [Fact]
    public void The_cache_is_bounded()
    {
        var h = new FileHasher(cacheCapacity: 3);
        for (var n = 0; n < 10; n++)
        {
            h.Hash(File($"f{n}.bin", [(byte)n, 1]), CancellationToken.None);
        }

        for (var n = 0; n < 10; n++)
        {
            h.Hash(File($"f{n}.bin", [(byte)n, 1]), CancellationToken.None);
        }

        Assert.True(h.CacheHits <= 3);
    }

    [Fact]
    public void A_file_open_for_writing_by_another_party_can_still_be_hashed()
    {
        var p = File("locked.bin", [1, 2, 3]);
        using var writer = new FileStream(p, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        Assert.Equal(MetadataState.Available, new FileHasher().Hash(p, CancellationToken.None).State);
    }

    [Fact]
    public void Cancellation_stops_a_read()
    {
        var p = File("d.bin", new byte[1024 * 1024]);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => new FileHasher().Hash(p, cts.Token));
    }
}

public sealed class CommandLinePolicyTests
{
    private const string Secret = "--password=hunter2";

    [Fact]
    public void The_default_policy_records_nothing()
    {
        var r = CommandLineSummariser.Summarise("tool.exe " + Secret, CommandLinePolicy.None);
        Assert.Equal(MetadataState.NotRequested, r.State);
        Assert.Null(r.Length);
        Assert.Null(r.Sha256);
    }

    [Fact]
    public void Length_and_hash_never_contain_the_text()
    {
        var r = CommandLineSummariser.Summarise("tool.exe " + Secret, CommandLinePolicy.LengthAndHash);
        Assert.Equal(MetadataState.Available, r.State);
        Assert.Equal(9 + Secret.Length, r.Length);
        Assert.Equal(64, r.Sha256!.Length);
        Assert.DoesNotContain("hunter2", JsonSerializer.Serialize(r), StringComparison.Ordinal);
    }

    [Fact]
    public void The_same_command_line_hashes_the_same_and_different_ones_differ()
    {
        var a = CommandLineSummariser.Summarise("a b", CommandLinePolicy.LengthAndHash);
        Assert.Equal(a.Sha256, CommandLineSummariser.Summarise("a b", CommandLinePolicy.LengthAndHash).Sha256);
        Assert.NotEqual(a.Sha256, CommandLineSummariser.Summarise("a c", CommandLinePolicy.LengthAndHash).Sha256);
    }

    [Fact]
    public void Missing_and_oversized_command_lines_are_explained()
    {
        Assert.Equal(MetadataState.Unsupported, CommandLineSummariser.Summarise(null, CommandLinePolicy.LengthAndHash).State);
        Assert.Equal(MetadataState.Skipped, CommandLineSummariser.Summarise(new string('a', 40_000), CommandLinePolicy.LengthAndHash).State);
    }
}

public sealed class ProviderTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("matter-prov-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private sealed class FakeInspector(ProcessProbe probe) : IProcessInspector
    {
        public int Calls { get; private set; }

        public ProcessProbe Probe(ProcessIdentity identity)
        {
            Calls++;
            return probe;
        }
    }

    private sealed class FakeCommandLines(string? text) : ICommandLineSource
    {
        public string? TryRead(ProcessIdentity identity) => text;
    }

    private static readonly SecurityContextInfo Ctx = new() { State = MetadataState.Available, UserSid = "S-1-5-18", Integrity = IntegrityLevel.System, IsElevated = true, SessionId = 0 };

    private string Exe(byte[] content)
    {
        var p = Path.Combine(_dir, "a.exe");
        File.WriteAllBytes(p, content);
        return p;
    }

    private static EnrichmentRequest Req => new(T.Id(5, 1), null);

    [Fact]
    public void A_live_process_gets_path_hash_and_security_context()
    {
        var path = Exe(Encoding.ASCII.GetBytes("abc"));
        var provider = new ProcessMetadataProvider(new FakeInspector(new ProcessProbe { State = MetadataState.Available, ImagePath = path, Security = Ctx }), new FileHasher());
        var p = provider.Collect(Req, includeFileContent: true, CancellationToken.None);
        Assert.Equal(MetadataState.Available, p.ImagePathState);
        Assert.Equal(path, p.ImagePath);
        Assert.Equal("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD", p.Hash.Sha256);
        Assert.Equal(IntegrityLevel.System, p.Security.Integrity);
        Assert.Equal(MetadataState.Unsupported, p.Signature.State);
        Assert.Equal(MetadataState.NotRequested, p.CommandLine.State);
        AssertValid(p);
    }

    [Theory]
    [InlineData(MetadataState.ProcessExited)]
    [InlineData(MetadataState.AccessDenied)]
    [InlineData(MetadataState.IdentityMismatch)]
    [InlineData(MetadataState.Failed)]
    public void An_unavailable_process_is_explained_and_nothing_is_read_on_its_behalf(MetadataState state)
    {
        var path = Exe([1]);
        var provider = new ProcessMetadataProvider(new FakeInspector(new ProcessProbe { State = state, ImagePath = path }), new FileHasher());
        var p = provider.Collect(Req, includeFileContent: true, CancellationToken.None);
        Assert.Equal(state, p.ImagePathState);
        Assert.Null(p.ImagePath);
        Assert.Equal(state, p.Hash.State);
        Assert.Equal(state, p.Security.State);
        Assert.Null(p.Hash.Sha256);
        AssertValid(p);
    }

    [Fact]
    public void Under_pressure_file_content_is_not_read()
    {
        var path = Exe([1, 2]);
        var hasher = new FileHasher();
        var provider = new ProcessMetadataProvider(new FakeInspector(new ProcessProbe { State = MetadataState.Available, ImagePath = path, Security = Ctx }), hasher);
        var p = provider.Collect(Req, includeFileContent: false, CancellationToken.None);
        Assert.Equal(MetadataState.Skipped, p.Hash.State);
        Assert.Equal(0, hasher.BytesHashed);
        Assert.Equal(path, p.ImagePath);
        AssertValid(p);
    }

    [Fact]
    public void An_unreadable_image_path_is_reported_without_guessing()
    {
        var provider = new ProcessMetadataProvider(new FakeInspector(new ProcessProbe { State = MetadataState.Available, ImagePath = null, Security = Ctx }), new FileHasher());
        var p = provider.Collect(Req, true, CancellationToken.None);
        Assert.Equal(MetadataState.AccessDenied, p.ImagePathState);
        Assert.Equal(MetadataState.Unsupported, p.Hash.State);
        AssertValid(p);
    }

    [Fact]
    public void Command_line_metadata_follows_policy_and_never_includes_text()
    {
        var probe = new ProcessProbe { State = MetadataState.Available, ImagePath = Exe([1]), Security = Ctx };
        var none = new ProcessMetadataProvider(new FakeInspector(probe), new FileHasher(), commandLines: new FakeCommandLines("x --token=abc"));
        Assert.Equal(MetadataState.NotRequested, none.Collect(Req, true, CancellationToken.None).CommandLine.State);

        var on = new ProcessMetadataProvider(new FakeInspector(probe), new FileHasher(), commandLines: new FakeCommandLines("x --token=abc"), commandLinePolicy: CommandLinePolicy.LengthAndHash);
        var p = on.Collect(Req, true, CancellationToken.None);
        Assert.Equal(13, p.CommandLine.Length);
        Assert.DoesNotContain("abc", JsonSerializer.Serialize(p), StringComparison.Ordinal);
        AssertValid(p);

        var noSource = new ProcessMetadataProvider(new FakeInspector(probe), new FileHasher(), commandLinePolicy: CommandLinePolicy.LengthAndHash);
        Assert.Equal(MetadataState.Unsupported, noSource.Collect(Req, true, CancellationToken.None).CommandLine.State);
    }

    internal static void AssertValid(ProcessEnrichedPayload payload)
    {
        var evt = new TelemetryEvent
        {
            EventId = Guid.NewGuid(),
            DedupKey = "k",
            Provenance = new TelemetryProvenance { CollectorId = "process_enrichment", CollectorVersion = "1", Source = TelemetrySource.ProcessEnrichment, Mechanism = "m", TimeBasis = TimeBasis.Observed },
            CollectorEpoch = Guid.NewGuid(),
            CollectorSequence = 1,
            SourceTimeUtc = T.Zero,
            CollectedAtUtc = T.Zero,
            Subject = T.Id(5, 1),
            Payload = payload,
        };
        var result = TelemetryEventValidator.Validate(evt, T.Zero.AddMinutes(1));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }
}

public sealed class EnrichmentValidationTests
{
    private static ProcessEnrichedPayload Good() => T.Meta(@"C:\a.exe", T.Hash('A'), "S-1-5-18", IntegrityLevel.System);

    private static bool Valid(ProcessEnrichedPayload p)
    {
        var evt = new TelemetryEvent
        {
            EventId = Guid.NewGuid(),
            DedupKey = "k",
            Provenance = new TelemetryProvenance { CollectorId = "c", CollectorVersion = "1", Source = TelemetrySource.ProcessEnrichment, Mechanism = "m", TimeBasis = TimeBasis.Observed },
            CollectorEpoch = Guid.NewGuid(),
            CollectorSequence = 1,
            SourceTimeUtc = T.Zero,
            CollectedAtUtc = T.Zero,
            Subject = T.Id(5, 1),
            Payload = p,
        };
        return TelemetryEventValidator.Validate(evt, T.Zero.AddMinutes(1)).IsValid;
    }

    [Fact]
    public void A_well_formed_payload_is_accepted() => Assert.True(Valid(Good()));

    [Fact]
    public void Malformed_hashes_are_rejected()
    {
        Assert.False(Valid(Good() with { Hash = new FileHashInfo { State = MetadataState.Available, Sha256 = "abc" } }));
        Assert.False(Valid(Good() with { Hash = new FileHashInfo { State = MetadataState.Available, Sha256 = new string('a', 64) } }));
        Assert.False(Valid(Good() with { Hash = new FileHashInfo { State = MetadataState.Available } }));
    }

    [Fact]
    public void Data_alongside_an_unavailable_state_is_rejected()
    {
        Assert.False(Valid(Good() with { Hash = new FileHashInfo { State = MetadataState.AccessDenied, Sha256 = T.Hash('A') } }));
        Assert.False(Valid(Good() with { Security = new SecurityContextInfo { State = MetadataState.ProcessExited, UserSid = "S-1-5-18" } }));
        Assert.False(Valid(Good() with { ImagePathState = MetadataState.ProcessExited }));
    }

    [Theory]
    [InlineData("S-1-5-18", true)]
    [InlineData("S-1-5-21-1-2-3-1001", true)]
    [InlineData("S-2-5-18", false)]
    [InlineData("S-1-5-x", false)]
    [InlineData("S-1-5", false)]
    [InlineData("'; DROP TABLE x;--", false)]
    public void Sids_are_checked_for_shape(string sid, bool ok)
    {
        Assert.Equal(ok, Valid(Good() with { Security = new SecurityContextInfo { State = MetadataState.Available, UserSid = sid, Integrity = IntegrityLevel.Medium } }));
    }

    [Fact]
    public void Command_line_data_is_rejected_when_the_policy_is_none()
    {
        Assert.False(Valid(Good() with { CommandLine = new CommandLineInfo { State = MetadataState.Available, Policy = CommandLinePolicy.None, Length = 3, Sha256 = T.Hash('B') } }));
        Assert.True(Valid(Good() with { CommandLine = new CommandLineInfo { State = MetadataState.Available, Policy = CommandLinePolicy.LengthAndHash, Length = 3, Sha256 = T.Hash('B') } }));
    }

    [Fact]
    public void Undefined_enum_values_publisher_length_and_thumbprints_are_rejected()
    {
        Assert.False(Valid(Good() with { Security = new SecurityContextInfo { State = MetadataState.Available, Integrity = (IntegrityLevel)99 } }));
        Assert.False(Valid(Good() with { Hash = new FileHashInfo { State = (MetadataState)99 } }));
        var sig = new SignatureInfo { State = MetadataState.Available, Kind = SignatureKind.EmbeddedUnverified, PublisherSubject = new string('a', 600) };
        Assert.False(Valid(Good() with { Signature = sig }));
        Assert.False(Valid(Good() with { Signature = sig with { PublisherSubject = "CN=x", CertificateThumbprint = "nothex" } }));
        Assert.True(Valid(Good() with { Signature = sig with { PublisherSubject = "CN=x", CertificateThumbprint = new string('A', 40) } }));
    }

    [Fact]
    public void Control_characters_in_the_path_are_rejected()
    {
        Assert.False(Valid(Good() with { ImagePath = "C:\\a\nb.exe" }));
    }
}

public sealed class CollectorAndPipelineTests
{
    private sealed class StaticInspector : IProcessInspector
    {
        public ProcessProbe Probe(ProcessIdentity identity) => new()
        {
            State = MetadataState.Available,
            ImagePath = null,
            Security = new SecurityContextInfo { State = MetadataState.Available, UserSid = "S-1-5-18", Integrity = IntegrityLevel.System },
        };
    }

    private static ProcessMetadataProvider Provider() => new(new StaticInspector(), new FileHasher());

    private static (ProcessEnrichmentCollector C, CollectorContext X, CaptureIngress I) Setup(int capacity = 4)
    {
        var c = new ProcessEnrichmentCollector(Provider(), new EnrichmentOptions { QueueCapacity = capacity });
        var i = new CaptureIngress();
        var x = new CollectorContext(c.Descriptor, Guid.NewGuid(), i, new ManualTimeProvider(), new InMemoryCheckpointStore());
        return (c, x, i);
    }

    [Fact]
    public void Scheduling_never_blocks_and_a_full_queue_refuses_and_counts()
    {
        var (c, _, _) = Setup(capacity: 3);
        var accepted = Enumerable.Range(1, 10).Count(n => c.TrySchedule(T.Id(n, n), null));
        Assert.Equal(3, accepted);
        Assert.Equal(10, c.Requested);
        Assert.Equal(7, c.Refused);
    }

    [Fact]
    public async Task A_request_becomes_a_valid_enrichment_event_with_the_right_subject_and_provenance()
    {
        var (c, x, i) = Setup();
        await c.ProcessOneAsync(new EnrichmentRequest(T.Id(5, 1), null), x, CancellationToken.None);
        var evt = Assert.Single(i.Events);
        Assert.Equal(T.Id(5, 1), evt.Subject);
        Assert.Equal(TelemetrySource.ProcessEnrichment, evt.Provenance.Source);
        Assert.IsType<ProcessEnrichedPayload>(evt.Payload);
        Assert.Equal("proc:enrich:5:" + T.Id(5, 1).StartTimeUtc.UtcTicks, evt.DedupKey);
        Assert.Equal(1, c.Completed);
    }

    [Fact]
    public async Task Under_pressure_the_worker_does_less_work_and_says_so()
    {
        var (c, x, i) = Setup();
        i.PressureValue = 0.95;
        await c.ProcessOneAsync(new EnrichmentRequest(T.Id(5, 1), null), x, CancellationToken.None);
        Assert.Equal(1, c.CompletedWithoutFileContent);
    }

    [Fact]
    public async Task The_worker_drains_the_queue_and_stops_on_cancellation()
    {
        var (c, x, i) = Setup(capacity: 16);
        for (var n = 1; n <= 5; n++)
        {
            Assert.True(c.TrySchedule(T.Id(n, n), null));
        }

        using var cts = new CancellationTokenSource();
        var run = c.RunAsync(x, cts.Token);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (i.Events.Count < 5 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(5, i.Events.Count);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
    }

    [Fact]
    public async Task Requests_queued_before_a_restart_survive_it()
    {
        var (c, x, i) = Setup(capacity: 16);
        c.TrySchedule(T.Id(1, 1), null);
        using (var first = new CancellationTokenSource())
        {
            await first.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => c.RunAsync(x, first.Token));
        }

        using var second = new CancellationTokenSource();
        var run = c.RunAsync(x, second.Token);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (i.Events.Count < 1 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Single(i.Events);
        await second.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
    }

    private sealed class FakeEnumerator : IProcessEnumerator
    {
        public List<ProcessSnapshotEntry> Current { get; set; } = [];

        public ProcessSnapshot Capture() => new([.. Current], 0);
    }

    private sealed class EngineIngress(ProcessIntelligenceEngine engine) : ITelemetryIngress
    {
        public double Pressure => 0;

        public bool TryEnqueue(TelemetryEvent telemetryEvent, TelemetryPriority priority)
        {
            engine.Apply(new ProcessedTelemetry { Event = telemetryEvent, ProcessedAtUtc = T.Zero });
            return true;
        }
    }

    [Fact]
    public async Task Snapshot_collection_feeds_the_engine_and_enrichment_completes_the_picture()
    {
        var enrichment = new ProcessEnrichmentCollector(Provider());
        var engine = new ProcessIntelligenceEngine(scheduler: enrichment);
        var ingress = new EngineIngress(engine);
        var time = new ManualTimeProvider();
        var enumerator = new FakeEnumerator();
        var snapshot = new ProcessSnapshotCollector(enumerator, new ProcessSnapshotOptions { EmitBaseline = true });
        var sx = new CollectorContext(snapshot.Descriptor, Guid.NewGuid(), ingress, time, new InMemoryCheckpointStore());
        var ex = new CollectorContext(enrichment.Descriptor, Guid.NewGuid(), ingress, time, new InMemoryCheckpointStore());

        var t0 = T.Zero.AddSeconds(-1000);
        enumerator.Current = [new ProcessSnapshotEntry(4, t0, null, @"C:\Windows\System32\services.exe")];
        snapshot.Poll(sx);
        Assert.Equal(ProcessOrigin.Baseline, engine.TryGet(new ProcessIdentity { ProcessId = 4, StartTimeUtc = t0 })!.Origin);

        var t1 = T.Zero.AddSeconds(-5);
        enumerator.Current = [.. enumerator.Current, new ProcessSnapshotEntry(8, t1, 4, @"C:\Users\bob\Downloads\svc.exe")];
        snapshot.Poll(sx);

        var child = new ProcessIdentity { ProcessId = 8, StartTimeUtc = t1 };
        Assert.Equal(EnrichmentStatus.Scheduled, engine.TryGet(child)!.Enrichment);

        await enrichment.ProcessOneAsync(new EnrichmentRequest(child, null), ex, CancellationToken.None);

        Assert.Equal(EnrichmentStatus.Completed, engine.TryGet(child)!.Enrichment);
        var ctx = new RelationshipDescriber().Describe(engine, child)!;
        Assert.Contains(RelationshipTag.ServiceStartedImageInUserWritableLocation, ctx.Tags);

        enumerator.Current = [enumerator.Current[0]];
        snapshot.Poll(sx);
        Assert.Equal(ExitKind.Observed, engine.TryGet(child)!.Exit);
    }
}

public sealed class SinkTests
{
    private sealed class FlakySink : ITelemetrySink
    {
        public int FailuresRemaining { get; set; }

        public int Writes { get; private set; }

        public ValueTask<Result> WriteBatchAsync(IReadOnlyList<ProcessedTelemetry> batch, CancellationToken cancellationToken)
        {
            if (FailuresRemaining > 0)
            {
                FailuresRemaining--;
                return ValueTask.FromResult(Result.Failure(new OperationError("test.down", "down")));
            }

            Writes++;
            return ValueTask.FromResult(Result.Success());
        }
    }

    [Fact]
    public async Task Events_are_applied_only_after_storage_accepts_them_and_retries_are_idempotent()
    {
        var inner = new FlakySink { FailuresRemaining = 1 };
        var engine = new ProcessIntelligenceEngine();
        var sink = new ProcessIntelligenceSink(inner, engine);
        var batch = new[] { T.Start(1, 0), T.Start(2, 1, 1) };

        var failed = await sink.WriteBatchAsync(batch, CancellationToken.None);
        Assert.True(failed.IsFailure);
        Assert.Equal(0, engine.GetDiagnostics().TrackedRunning);

        Assert.True((await sink.WriteBatchAsync(batch, CancellationToken.None)).IsSuccess);
        Assert.True((await sink.WriteBatchAsync(batch, CancellationToken.None)).IsSuccess);
        Assert.Equal(2, engine.GetDiagnostics().TrackedRunning);
        Assert.Equal(2, engine.GetDiagnostics().DuplicateEvents);
    }
}
