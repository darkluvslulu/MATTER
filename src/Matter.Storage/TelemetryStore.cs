using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Matter.Contracts;
using Matter.Core;
using Matter.Telemetry;
using Microsoft.Data.Sqlite;

namespace Matter.Storage;

/// <summary>
/// Bounded, durable telemetry storage. A batch is written in one transaction: all of it or none of it. Retention is a
/// row cap that removes the oldest rows first, so a flood cannot fill the disk. Events already present (same dedup
/// key) are ignored, which also removes duplicates replayed after a restart. Telemetry is not the audit log and is
/// not tamper-evident. Stored JSON is untrusted on read and is validated again.
/// </summary>
public sealed class TelemetryStore : ITelemetrySink
{
    public const int DefaultMaxRows = 1_000_000;

    private readonly SqliteConnection _connection;
    private readonly int _maxRows;

    public TelemetryStore(SqliteConnection connection, int maxRows = DefaultMaxRows)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxRows, 1);
        _connection = connection;
        _maxRows = maxRows;
    }

    public ValueTask<Result> WriteBatchAsync(IReadOnlyList<ProcessedTelemetry> batch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_connection)
        {
            try
            {
                using var tx = _connection.BeginTransaction(deferred: false);
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = """
                        INSERT OR IGNORE INTO telemetry_event
                            (event_id, dedup_key, collector_id, collector_epoch, sequence, source_time_utc, collected_utc, kind, notes, processed_utc, schema_version, payload_json)
                        VALUES ($id, $dedup, $collector, $epoch, $seq, $src, $col, $kind, $notes, $proc, $schema, $json);
                        """;
                    var id = cmd.Parameters.Add("$id", SqliteType.Text);
                    var dedup = cmd.Parameters.Add("$dedup", SqliteType.Text);
                    var collector = cmd.Parameters.Add("$collector", SqliteType.Text);
                    var epoch = cmd.Parameters.Add("$epoch", SqliteType.Text);
                    var seq = cmd.Parameters.Add("$seq", SqliteType.Integer);
                    var src = cmd.Parameters.Add("$src", SqliteType.Text);
                    var col = cmd.Parameters.Add("$col", SqliteType.Text);
                    var kind = cmd.Parameters.Add("$kind", SqliteType.Text);
                    var notes = cmd.Parameters.Add("$notes", SqliteType.Integer);
                    var proc = cmd.Parameters.Add("$proc", SqliteType.Text);
                    var schema = cmd.Parameters.Add("$schema", SqliteType.Integer);
                    var json = cmd.Parameters.Add("$json", SqliteType.Text);

                    foreach (var item in batch)
                    {
                        var e = item.Event;
                        id.Value = e.EventId.ToString("D");
                        dedup.Value = e.DedupKey;
                        collector.Value = e.Provenance.CollectorId;
                        epoch.Value = e.CollectorEpoch.ToString("D");
                        seq.Value = e.CollectorSequence;
                        src.Value = Iso(e.SourceTimeUtc);
                        col.Value = Iso(e.CollectedAtUtc);
                        kind.Value = e.Payload.GetType().Name;
                        notes.Value = (int)item.Notes;
                        proc.Value = Iso(item.ProcessedAtUtc);
                        schema.Value = e.SchemaVersion;
                        json.Value = JsonSerializer.Serialize(e);
                        cmd.ExecuteNonQuery();
                    }
                }

                using (var trim = _connection.CreateCommand())
                {
                    trim.Transaction = tx;
                    trim.CommandText = "DELETE FROM telemetry_event WHERE id <= (SELECT MAX(id) FROM telemetry_event) - $max;";
                    trim.Parameters.AddWithValue("$max", _maxRows);
                    trim.ExecuteNonQuery();
                }

                tx.Commit();
                return ValueTask.FromResult(Result.Success());
            }
            catch (SqliteException ex)
            {
                // The transaction is disposed without commit, so nothing from this batch is stored. The pipeline retries and accounts.
                return ValueTask.FromResult(Result.Failure(new OperationError("storage.telemetry_write_failed", $"SQLite error {ex.SqliteErrorCode}.")));
            }
            catch (JsonException ex)
            {
                return ValueTask.FromResult(Result.Failure(new OperationError("storage.telemetry_serialise_failed", $"Serialisation failed: {ex.GetType().Name}.")));
            }
        }
    }

    public Result<long> Count()
    {
        lock (_connection)
        {
            try
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM telemetry_event;";
                return Result.Success(Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture));
            }
            catch (SqliteException ex)
            {
                return Result.Failure<long>(new OperationError("storage.telemetry_read_failed", $"SQLite error {ex.SqliteErrorCode}."));
            }
        }
    }

    /// <summary>Reads up to <paramref name="limit"/> of the newest events, oldest first. Rows that fail validation are skipped and counted.</summary>
    public Result<TelemetryReadResult> ReadRecent(int limit, DateTimeOffset nowUtc)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        lock (_connection)
        {
            try
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = """
                    SELECT notes, processed_utc, payload_json FROM (
                        SELECT id, notes, processed_utc, payload_json FROM telemetry_event ORDER BY id DESC LIMIT $limit
                    ) ORDER BY id ASC;
                    """;
                cmd.Parameters.AddWithValue("$limit", limit);
                var events = new List<ProcessedTelemetry>();
                var invalid = 0;
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    TelemetryEvent? evt;
                    try
                    {
                        evt = JsonSerializer.Deserialize<TelemetryEvent>(reader.GetString(2));
                    }
                    catch (JsonException)
                    {
                        invalid++;
                        continue;
                    }

                    var options = new TelemetryValidationOptions { AllowSyntheticSource = true };
                    if (evt is null || !TelemetryEventValidator.Validate(evt, nowUtc, options).IsValid
                        || !DateTimeOffset.TryParse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var processed))
                    {
                        invalid++;
                        continue;
                    }

                    events.Add(new ProcessedTelemetry { Event = evt, Notes = (DeliveryNotes)reader.GetInt32(0), ProcessedAtUtc = processed });
                }

                return Result.Success(new TelemetryReadResult(events, invalid));
            }
            catch (SqliteException ex)
            {
                return Result.Failure<TelemetryReadResult>(new OperationError("storage.telemetry_read_failed", $"SQLite error {ex.SqliteErrorCode}."));
            }
        }
    }

    private static string Iso(DateTimeOffset value) => value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
}

public sealed record TelemetryReadResult(IReadOnlyList<ProcessedTelemetry> Events, int InvalidRows);
