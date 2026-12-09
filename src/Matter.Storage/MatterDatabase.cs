using System;
using System.Collections.Generic;
using Matter.Core;
using Microsoft.Data.Sqlite;

namespace Matter.Storage;

/// <summary>Opens a SQLite database with MATTER's required pragmas, migrates it and checks integrity.</summary>
public static class MatterDatabase
{
    /// <summary>Opens (creating if needed) and migrates the database at <paramref name="path"/>, or ":memory:" for tests.</summary>
    public static Result<SqliteConnection> Open(string path, TimeProvider time, IReadOnlyList<Migration>? migrations = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(time);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        };

        var connection = new SqliteConnection(builder.ConnectionString);
        try
        {
            connection.Open();
            Pragma(connection, "PRAGMA foreign_keys = ON;");
            Pragma(connection, "PRAGMA trusted_schema = OFF;");
            Pragma(connection, "PRAGMA synchronous = FULL;");
            if (!string.Equals(path, ":memory:", StringComparison.Ordinal))
            {
                Pragma(connection, "PRAGMA journal_mode = WAL;");
            }

            var migrated = MigrationRunner.Apply(connection, migrations ?? Schema.All, time);
            if (migrated.IsFailure)
            {
                connection.Dispose();
                return Result.Failure<SqliteConnection>(migrated.Error);
            }

            var integrity = CheckIntegrity(connection);
            if (integrity.IsFailure)
            {
                connection.Dispose();
                return Result.Failure<SqliteConnection>(integrity.Error);
            }

            return Result.Success(connection);
        }
        catch (SqliteException ex)
        {
            connection.Dispose();
            return Result.Failure<SqliteConnection>(new OperationError("storage.open_failed", $"Could not open the database (SQLite error {ex.SqliteErrorCode})."));
        }
    }

    /// <summary>Runs SQLite's integrity check; anything other than a single "ok" row is a failure.</summary>
    public static Result CheckIntegrity(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA integrity_check;";
        using var reader = cmd.ExecuteReader();
        var rows = 0;
        var ok = false;
        while (reader.Read())
        {
            rows++;
            ok = string.Equals(reader.GetString(0), "ok", StringComparison.Ordinal);
        }

        return rows == 1 && ok
            ? Result.Success()
            : Result.Failure(new OperationError("storage.integrity_failed", "The database failed its integrity check."));
    }

    private static void Pragma(SqliteConnection connection, string sql)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
