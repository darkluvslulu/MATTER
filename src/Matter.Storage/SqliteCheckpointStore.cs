using System;
using System.Globalization;
using Matter.Core;
using Matter.Telemetry;
using Microsoft.Data.Sqlite;

namespace Matter.Storage;

/// <summary>Durable collector checkpoints (for example the last event log record id) so a restart resumes where it stopped.</summary>
public sealed class SqliteCheckpointStore : ICheckpointStore
{
    private readonly SqliteConnection _connection;
    private readonly TimeProvider _time;

    public SqliteCheckpointStore(SqliteConnection connection, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(time);
        _connection = connection;
        _time = time;
    }

    public Result<long?> Load(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        lock (_connection)
        {
            try
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT value FROM collector_checkpoint WHERE key = $key;";
                cmd.Parameters.AddWithValue("$key", key);
                var value = cmd.ExecuteScalar();
                return Result.Success<long?>(value is null ? null : Convert.ToInt64(value, CultureInfo.InvariantCulture));
            }
            catch (SqliteException ex)
            {
                return Result.Failure<long?>(new OperationError("storage.checkpoint_read_failed", $"SQLite error {ex.SqliteErrorCode}."));
            }
        }
    }

    public Result Save(string key, long value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        lock (_connection)
        {
            try
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO collector_checkpoint (key, value, updated_utc) VALUES ($key, $value, $at)
                    ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_utc = excluded.updated_utc;
                    """;
                cmd.Parameters.AddWithValue("$key", key);
                cmd.Parameters.AddWithValue("$value", value);
                cmd.Parameters.AddWithValue("$at", _time.GetUtcNow().UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
                cmd.ExecuteNonQuery();
                return Result.Success();
            }
            catch (SqliteException ex)
            {
                return Result.Failure(new OperationError("storage.checkpoint_write_failed", $"SQLite error {ex.SqliteErrorCode}."));
            }
        }
    }
}
