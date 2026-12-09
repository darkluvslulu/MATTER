using System;
using System.Collections.Generic;
using System.IO;
using Matter.Contracts;
using Matter.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Matter.Storage.Tests;

public sealed class StorageTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("matter-storage-").FullName;
    private readonly TimeProvider _time = TimeProvider.System;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private static AuditRecord Draft(string action = "response.quarantine_file", string? target = "C:\\x\\a.bin") => new()
    {
        AuditId = Guid.NewGuid(),
        OccurredAtUtc = new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero),
        Sequence = 0,
        Actor = "S-1-5-18",
        Action = action,
        Target = target,
        Outcome = AuditOutcome.Succeeded,
    };

    private SqliteConnection OpenMemory()
    {
        var r = MatterDatabase.Open(":memory:", _time);
        Assert.True(r.IsSuccess, r.IsFailure ? r.Error.ToString() : null);
        return r.Value;
    }

    private static void Exec(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    [Fact]
    public void Open_AppliesMigrationsAndPassesIntegrity()
    {
        using var c = OpenMemory();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM schema_migrations;";
        Assert.Equal(Schema.All.Count, Convert.ToInt32(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture));
        Assert.True(MatterDatabase.CheckIntegrity(c).IsSuccess);
    }

    [Fact]
    public void Open_FileDatabase_UsesWalAndReopensWithoutReapplying()
    {
        var path = Path.Combine(_dir, "m.db");
        using (var first = MatterDatabase.Open(path, _time).Value)
        {
            using var cmd = first.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode;";
            Assert.Equal("wal", cmd.ExecuteScalar());
        }

        using var second = MatterDatabase.Open(path, _time).Value;
        using var count = second.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM schema_migrations;";
        Assert.Equal(Schema.All.Count, Convert.ToInt32(count.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Open_ForeignKeysEnabled()
    {
        using var c = OpenMemory();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys;";
        Assert.Equal(1L, cmd.ExecuteScalar());
    }

    [Fact]
    public void Open_DatabaseNewerThanBuild_IsRefused()
    {
        var path = Path.Combine(_dir, "new.db");
        var v1 = new List<Migration> { new(1, "a", "CREATE TABLE t1 (id INTEGER) STRICT;") };
        var v2 = new List<Migration>(v1) { new(2, "b", "CREATE TABLE t2 (id INTEGER) STRICT;") };
        MatterDatabase.Open(path, _time, v2).Value.Dispose();

        var downgrade = MatterDatabase.Open(path, _time, v1);
        Assert.True(downgrade.IsFailure);
        Assert.Equal("storage.database_newer", downgrade.Error.Code);
    }

    [Fact]
    public void Open_EditedAppliedMigration_IsRefused()
    {
        var path = Path.Combine(_dir, "edit.db");
        MatterDatabase.Open(path, _time, [new(1, "a", "CREATE TABLE t1 (id INTEGER) STRICT;")]).Value.Dispose();

        var edited = MatterDatabase.Open(path, _time, [new(1, "a", "CREATE TABLE t1 (id INTEGER, extra TEXT) STRICT;")]);
        Assert.True(edited.IsFailure);
        Assert.Equal("storage.migration_modified", edited.Error.Code);
    }

    [Fact]
    public void FailingMigration_RollsBackCompletely()
    {
        var path = Path.Combine(_dir, "fail.db");
        var bad = new List<Migration>
        {
            new(1, "ok", "CREATE TABLE good (id INTEGER) STRICT;"),
            new(2, "bad", "CREATE TABLE half (id INTEGER) STRICT; INSERT INTO nonexistent VALUES (1);"),
        };

        var r = MatterDatabase.Open(path, _time, bad);
        Assert.True(r.IsFailure);
        Assert.Equal("storage.migration_failed", r.Error.Code);

        // Version 1 stays applied; the half-applied version 2 must not exist.
        using var c = MatterDatabase.Open(path, _time, [bad[0]]).Value;
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name = 'half';";
        Assert.Equal(0L, cmd.ExecuteScalar());
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(1, 1)]
    public void MigrationList_WithGapOrDuplicate_IsRejected(int a, int b)
    {
        var r = MatterDatabase.Open(":memory:", _time, [new(a, "x", "SELECT 1;"), new(b, "y", "SELECT 1;")]);
        Assert.True(r.IsFailure);
        Assert.Equal("storage.migration_list_invalid", r.Error.Code);
    }

    [Fact]
    public void Open_CorruptFile_IsRefused()
    {
        var path = Path.Combine(_dir, "corrupt.db");
        File.WriteAllText(path, new string('x', 8192));
        var r = MatterDatabase.Open(path, _time);
        Assert.True(r.IsFailure);
    }

    [Fact]
    public void Audit_AppendAssignsSequentialNumbersAndVerifies()
    {
        using var c = OpenMemory();
        var store = new AuditStore(c);
        Assert.Equal(1, store.Append(Draft()).Value);
        Assert.Equal(2, store.Append(Draft("response.restore_file")).Value);
        Assert.Equal(2, store.Verify().Value);
    }

    [Fact]
    public void Audit_EmptyLog_Verifies()
    {
        using var c = OpenMemory();
        Assert.Equal(0, new AuditStore(c).Verify().Value);
    }

    [Fact]
    public void Audit_InvalidRecord_IsRejectedAndNotStored()
    {
        using var c = OpenMemory();
        var store = new AuditStore(c);
        var bad = store.Append(Draft("NOT VALID ACTION"));
        Assert.True(bad.IsFailure);
        Assert.Equal("storage.audit_invalid", bad.Error.Code);
        Assert.Equal(0, store.Verify().Value);
        Assert.Equal(1, store.Append(Draft()).Value);
    }

    [Fact]
    public void Audit_UpdateAndDelete_AreBlockedByTriggers()
    {
        using var c = OpenMemory();
        new AuditStore(c).Append(Draft());
        Assert.Throws<SqliteException>(() => Exec(c, "UPDATE audit_log SET actor = 'S-1-5-32-544';"));
        Assert.Throws<SqliteException>(() => Exec(c, "DELETE FROM audit_log;"));
    }

    [Fact]
    public void Audit_EditedRow_IsDetected()
    {
        using var c = OpenMemory();
        var store = new AuditStore(c);
        store.Append(Draft());
        store.Append(Draft("response.restore_file"));
        Exec(c, "DROP TRIGGER audit_log_no_update;");
        Exec(c, "UPDATE audit_log SET actor = 'S-1-5-32-544' WHERE sequence = 1;");
        var r = store.Verify();
        Assert.True(r.IsFailure);
        Assert.Equal("storage.audit_tampered", r.Error.Code);
    }

    [Fact]
    public void Audit_DeletedMiddleRow_IsDetectedAsGap()
    {
        using var c = OpenMemory();
        var store = new AuditStore(c);
        for (var i = 0; i < 3; i++)
        {
            store.Append(Draft());
        }

        Exec(c, "DROP TRIGGER audit_log_no_delete;");
        Exec(c, "DELETE FROM audit_log WHERE sequence = 2;");
        Assert.Equal("storage.audit_gap", store.Verify().Error.Code);
    }

    [Fact]
    public void Audit_TruncatedTail_IsNotDetectableFromChainAlone()
    {
        // Documents a known limitation (ADR-0021): removing the newest rows leaves a valid shorter chain.
        using var c = OpenMemory();
        var store = new AuditStore(c);
        store.Append(Draft());
        store.Append(Draft());
        Exec(c, "DROP TRIGGER audit_log_no_delete;");
        Exec(c, "DELETE FROM audit_log WHERE sequence = 2;");
        Assert.Equal(1, store.Verify().Value);
    }

    [Fact]
    public void Audit_SqlMetacharactersInFields_AreStoredLiterally()
    {
        using var c = OpenMemory();
        var store = new AuditStore(c);
        Assert.True(store.Append(Draft(target: "x'); DROP TABLE audit_log;--")).IsSuccess);
        Assert.Equal(1, store.Verify().Value);
    }

    [Fact]
    public void Audit_ChainSurvivesReopen()
    {
        var path = Path.Combine(_dir, "a.db");
        using (var c1 = MatterDatabase.Open(path, _time).Value)
        {
            new AuditStore(c1).Append(Draft());
        }

        using var c2 = MatterDatabase.Open(path, _time).Value;
        var store = new AuditStore(c2);
        Assert.Equal(2, store.Append(Draft()).Value);
        Assert.Equal(2, store.Verify().Value);
    }
}
