using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Telemetry;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Matter.Storage.Tests;

public sealed class TelemetryStorageTests
{
    private static readonly DateTimeOffset Base = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static SqliteConnection Open(string path = ":memory:")
    {
        var r = MatterDatabase.Open(path, new FixedTime(Base));
        Assert.True(r.IsSuccess);
        return r.Value;
    }

    private static ProcessedTelemetry Item(long seq, string? dedup = null) => new()
    {
        ProcessedAtUtc = Base,
        Notes = DeliveryNotes.Late,
        Event = new TelemetryEvent
        {
            EventId = Guid.NewGuid(),
            DedupKey = dedup ?? $"k{seq}",
            Provenance = new TelemetryProvenance { CollectorId = "c", CollectorVersion = "1", Source = TelemetrySource.Synthetic, Mechanism = "m", TimeBasis = TimeBasis.Source },
            CollectorEpoch = Guid.NewGuid(),
            CollectorSequence = seq,
            SourceTimeUtc = Base,
            CollectedAtUtc = Base,
            Payload = new ServiceInstalledPayload { ServiceName = "svc" },
        },
    };

    [Fact]
    public async Task Events_round_trip_with_notes()
    {
        using var db = Open();
        var store = new TelemetryStore(db);
        Assert.True((await store.WriteBatchAsync([Item(1), Item(2)], Ct)).IsSuccess);
        var read = store.ReadRecent(10, Base.AddMinutes(1)).Value;
        Assert.Equal(2, read.Events.Count);
        Assert.Equal(0, read.InvalidRows);
        Assert.Equal(DeliveryNotes.Late, read.Events[0].Notes);
        Assert.IsType<ServiceInstalledPayload>(read.Events[0].Event.Payload);
    }

    [Fact]
    public async Task Duplicate_dedup_keys_are_stored_once()
    {
        using var db = Open();
        var store = new TelemetryStore(db);
        await store.WriteBatchAsync([Item(1, "same"), Item(2, "same")], Ct);
        Assert.Equal(1, store.Count().Value);
    }

    [Fact]
    public async Task Retention_cap_removes_the_oldest_rows_only()
    {
        using var db = Open();
        var store = new TelemetryStore(db, maxRows: 100);
        for (var batch = 0; batch < 10; batch++)
        {
            await store.WriteBatchAsync([.. Enumerable.Range(batch * 50 + 1, 50).Select(n => Item(n))], Ct);
        }

        Assert.Equal(100, store.Count().Value);
        var seqs = store.ReadRecent(1000, Base.AddMinutes(1)).Value.Events.Select(e => e.Event.CollectorSequence).ToList();
        Assert.Equal(401, seqs.Min());
        Assert.Equal(500, seqs.Max());
    }

    [Fact]
    public async Task A_failing_batch_is_rolled_back_completely_and_reported_as_failure()
    {
        using var db = Open();
        var store = new TelemetryStore(db);
        await store.WriteBatchAsync([Item(1)], Ct);
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = "CREATE TRIGGER fail_on_poison BEFORE INSERT ON telemetry_event WHEN NEW.dedup_key = 'poison' BEGIN SELECT RAISE(ABORT, 'simulated storage failure'); END;";
            cmd.ExecuteNonQuery();
        }

        var result = await store.WriteBatchAsync([Item(2), Item(3, "poison"), Item(4)], Ct);
        Assert.True(result.IsFailure);
        Assert.Equal("storage.telemetry_write_failed", result.Error.Code);
        Assert.Equal(1, store.Count().Value);
    }

    [Fact]
    public async Task Missing_table_is_reported_as_failure_not_an_exception()
    {
        using var db = Open();
        var store = new TelemetryStore(db);
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = "DROP TABLE telemetry_event;";
            cmd.ExecuteNonQuery();
        }

        Assert.True((await store.WriteBatchAsync([Item(1)], Ct)).IsFailure);
        Assert.True(store.Count().IsFailure);
    }

    [Fact]
    public async Task Tampered_rows_are_skipped_and_counted_on_read()
    {
        using var db = Open();
        var store = new TelemetryStore(db);
        await store.WriteBatchAsync([Item(1), Item(2), Item(3)], Ct);
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = "UPDATE telemetry_event SET payload_json = '{\"not\":\"an event\"}' WHERE dedup_key = 'k1'; UPDATE telemetry_event SET payload_json = replace(payload_json, 'service.installed', 'rootkit') WHERE dedup_key = 'k2';";
            cmd.ExecuteNonQuery();
        }

        var read = store.ReadRecent(10, Base.AddMinutes(1)).Value;
        Assert.Single(read.Events);
        Assert.Equal(2, read.InvalidRows);
    }

    [Fact]
    public void Checkpoints_upsert_and_report_missing_keys_as_null()
    {
        using var db = Open();
        var cp = new SqliteCheckpointStore(db, new FixedTime(Base));
        Assert.Null(cp.Load("eventlog:Security").Value);
        Assert.True(cp.Save("eventlog:Security", 41).IsSuccess);
        Assert.True(cp.Save("eventlog:Security", 42).IsSuccess);
        Assert.Equal(42, cp.Load("eventlog:Security").Value);
    }

    [Fact]
    public void Checkpoint_failures_are_reported()
    {
        using var db = Open();
        var cp = new SqliteCheckpointStore(db, new FixedTime(Base));
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = "DROP TABLE collector_checkpoint;";
            cmd.ExecuteNonQuery();
        }

        Assert.True(cp.Save("k", 1).IsFailure);
        Assert.True(cp.Load("k").IsFailure);
    }

    [Fact]
    public async Task Telemetry_and_checkpoints_survive_a_restart_of_the_database_connection()
    {
        var path = Path.Combine(Path.GetTempPath(), $"matter-telemetry-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = Open(path))
            {
                await new TelemetryStore(db).WriteBatchAsync([Item(1)], Ct);
                new SqliteCheckpointStore(db, new FixedTime(Base)).Save("c", 7);
            }

            SqliteConnection.ClearAllPools();
            using var reopened = Open(path);
            Assert.Equal(1, new TelemetryStore(reopened).Count().Value);
            Assert.Equal(7, new SqliteCheckpointStore(reopened, new FixedTime(Base)).Load("c").Value);
        }
        finally
        {
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*"))
            {
                File.Delete(f);
            }
        }
    }

    [Fact]
    public async Task Pipeline_persists_through_the_real_store_and_records_sink_outage_as_a_gap()
    {
        using var db = Open();
        var store = new TelemetryStore(db);
        var time = new ManualClock(Base);
        var options = new TelemetryOptions { Validation = new TelemetryValidationOptions { AllowSyntheticSource = true } };
        using var pipeline = new TelemetryPipeline(options, store, time, (_, _) => Task.CompletedTask);
        var ctx = new CollectorContext(new CollectorDescriptor("c", "1", TelemetrySource.Synthetic, "m"), Guid.NewGuid(), pipeline, time, new InMemoryCheckpointStore());
        ctx.Emit(Draft("a"));
        await pipeline.PumpAsync(Ct);
        time.Advance(TimeSpan.FromSeconds(5));

        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = "ALTER TABLE telemetry_event RENAME TO telemetry_event_offline;";
            cmd.ExecuteNonQuery();
        }

        await pipeline.PumpAsync(Ct);
        Assert.True(pipeline.SinkFailing);
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = "ALTER TABLE telemetry_event_offline RENAME TO telemetry_event;";
            cmd.ExecuteNonQuery();
        }

        for (var i = 0; i < 5; i++)
        {
            await pipeline.PumpAsync(Ct);
            time.Advance(TimeSpan.FromSeconds(5));
        }

        Assert.False(pipeline.SinkFailing);
        var stored = store.ReadRecent(100, time.GetUtcNow()).Value.Events;
        Assert.Contains(stored, e => e.Event.Payload is ServiceInstalledPayload);
        Assert.Contains(stored, e => e.Event.Payload is CollectionGapPayload { Reason: CollectionGapReason.SinkFailure });
    }

    private static TelemetryDraft Draft(string key) => new()
    {
        DedupKey = key,
        SourceTimeUtc = Base,
        TimeBasis = TimeBasis.Observed,
        Payload = new ServiceInstalledPayload { ServiceName = "svc" },
    };

    private sealed class ManualClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
