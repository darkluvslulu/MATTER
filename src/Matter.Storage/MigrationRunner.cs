using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Matter.Core;
using Microsoft.Data.Sqlite;

namespace Matter.Storage;

/// <summary>
/// Applies forward-only migrations, each in its own transaction. Fails closed: a database newer than this build,
/// an edited historical migration, a gap in applied versions or a bad migration list all refuse to proceed
/// and leave the database unchanged by the failing step.
/// </summary>
public static class MigrationRunner
{
    public static Result<int> Apply(SqliteConnection connection, IReadOnlyList<Migration> migrations, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(migrations);
        ArgumentNullException.ThrowIfNull(time);

        var ordered = migrations.OrderBy(m => m.Version).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            if (ordered[i].Version != i + 1)
            {
                return Result.Failure<int>(new OperationError("storage.migration_list_invalid", "Migration versions must be unique and contiguous from 1."));
            }

            if (string.IsNullOrWhiteSpace(ordered[i].Sql))
            {
                return Result.Failure<int>(new OperationError("storage.migration_list_invalid", $"Migration {ordered[i].Version} has no SQL."));
            }
        }

        Execute(connection, "CREATE TABLE IF NOT EXISTS schema_migrations (version INTEGER PRIMARY KEY, description TEXT NOT NULL, checksum TEXT NOT NULL, applied_utc TEXT NOT NULL) STRICT;");

        var applied = ReadApplied(connection);
        if (applied.Keys.Any(v => v > ordered.Count))
        {
            return Result.Failure<int>(new OperationError("storage.database_newer", "The database was created by a newer version of MATTER; refusing to open it."));
        }

        for (var v = 1; v <= applied.Count; v++)
        {
            if (!applied.TryGetValue(v, out var checksum))
            {
                return Result.Failure<int>(new OperationError("storage.migration_gap", $"Applied migrations are not contiguous (missing {v})."));
            }

            if (!string.Equals(checksum, ordered[v - 1].Checksum, StringComparison.Ordinal))
            {
                return Result.Failure<int>(new OperationError("storage.migration_modified", $"Applied migration {v} no longer matches its recorded checksum."));
            }
        }

        foreach (var m in ordered.Where(m => !applied.ContainsKey(m.Version)))
        {
            using var tx = connection.BeginTransaction();
            try
            {
                using (var cmd = connection.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = m.Sql;
                    cmd.ExecuteNonQuery();
                }

                using (var rec = connection.CreateCommand())
                {
                    rec.Transaction = tx;
                    rec.CommandText = "INSERT INTO schema_migrations (version, description, checksum, applied_utc) VALUES ($v, $d, $c, $t);";
                    rec.Parameters.AddWithValue("$v", m.Version);
                    rec.Parameters.AddWithValue("$d", m.Description);
                    rec.Parameters.AddWithValue("$c", m.Checksum);
                    rec.Parameters.AddWithValue("$t", time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
                    rec.ExecuteNonQuery();
                }

                tx.Commit();
            }
            catch (SqliteException ex)
            {
                // Dispose of tx rolls back. Only the SQLite error code is surfaced; statement text is not.
                return Result.Failure<int>(new OperationError("storage.migration_failed", $"Migration {m.Version} failed (SQLite error {ex.SqliteErrorCode}); rolled back."));
            }
        }

        return Result.Success(ordered.Count);
    }

    private static Dictionary<int, string> ReadApplied(SqliteConnection connection)
    {
        var result = new Dictionary<int, string>();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT version, checksum FROM schema_migrations ORDER BY version;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result[reader.GetInt32(0)] = reader.GetString(1);
        }

        return result;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
