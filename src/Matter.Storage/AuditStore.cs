using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Matter.Contracts;
using Matter.Core;
using Microsoft.Data.Sqlite;

namespace Matter.Storage;

/// <summary>
/// Append-only, hash-chained audit log. Each record's hash covers its content and the previous hash, so
/// edits, deletions and reordering are detectable by <see cref="Verify"/>. This is tamper-evidence only:
/// an attacker with full write access to the file can rebuild the whole chain, so the chain head must also be
/// anchored somewhere the attacker cannot write (future work, see ADR-0021).
/// </summary>
public sealed class AuditStore
{
    private static readonly byte[] Genesis = new byte[SHA256.HashSizeInBytes];

    private readonly SqliteConnection _connection;

    public AuditStore(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        _connection = connection;
    }

    /// <summary>Validates and appends a record, assigning its sequence number. Invalid records are rejected and not stored.</summary>
    public Result<long> Append(AuditRecord draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        using var tx = _connection.BeginTransaction(deferred: false);
        try
        {
            var (lastSequence, lastHash) = ReadHead(tx);
            var record = draft with { Sequence = lastSequence + 1 };
            var validation = AuditRecordValidator.Validate(record);
            if (!validation.IsValid)
            {
                return Result.Failure<long>(new OperationError("storage.audit_invalid", "The audit record failed validation: " + string.Join("; ", validation.Errors)));
            }

            var hash = ComputeHash(record, lastHash);
            using var cmd = _connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO audit_log (sequence, audit_id, occurred_utc, actor, action, target, outcome, reason, correlation_id, prev_hash, hash)
                VALUES ($seq, $id, $at, $actor, $action, $target, $outcome, $reason, $corr, $prev, $hash);
                """;
            cmd.Parameters.AddWithValue("$seq", record.Sequence);
            cmd.Parameters.AddWithValue("$id", record.AuditId.ToString("D"));
            cmd.Parameters.AddWithValue("$at", record.OccurredAtUtc.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("$actor", record.Actor);
            cmd.Parameters.AddWithValue("$action", record.Action);
            cmd.Parameters.AddWithValue("$target", (object?)record.Target ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$outcome", (int)record.Outcome);
            cmd.Parameters.AddWithValue("$reason", (object?)record.Reason ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$corr", record.CorrelationId is { } c ? c.ToString("D") : DBNull.Value);
            cmd.Parameters.AddWithValue("$prev", lastHash);
            cmd.Parameters.AddWithValue("$hash", hash);
            cmd.ExecuteNonQuery();
            tx.Commit();
            return Result.Success(record.Sequence);
        }
        catch (SqliteException ex)
        {
            return Result.Failure<long>(new OperationError("storage.audit_write_failed", $"The audit record could not be written (SQLite error {ex.SqliteErrorCode})."));
        }
    }

    /// <summary>Recomputes the whole chain. Fails on the first mismatch, sequence gap or malformed row.</summary>
    public Result<long> Verify()
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT sequence, audit_id, occurred_utc, actor, action, target, outcome, reason, correlation_id, prev_hash, hash FROM audit_log ORDER BY sequence;";
        using var reader = cmd.ExecuteReader();
        var expectedSequence = 1L;
        var previous = Genesis;
        while (reader.Read())
        {
            var sequence = reader.GetInt64(0);
            if (sequence != expectedSequence)
            {
                return Result.Failure<long>(new OperationError("storage.audit_gap", $"Audit sequence gap: expected {expectedSequence}, found {sequence}."));
            }

            AuditRecord record;
            try
            {
                record = new AuditRecord
                {
                    Sequence = sequence,
                    AuditId = Guid.Parse(reader.GetString(1)),
                    OccurredAtUtc = DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                    Actor = reader.GetString(3),
                    Action = reader.GetString(4),
                    Target = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Outcome = (AuditOutcome)reader.GetInt32(6),
                    Reason = reader.IsDBNull(7) ? null : reader.GetString(7),
                    CorrelationId = reader.IsDBNull(8) ? null : Guid.Parse(reader.GetString(8)),
                };
            }
            catch (FormatException)
            {
                return Result.Failure<long>(new OperationError("storage.audit_malformed", $"Audit row {sequence} is malformed."));
            }

            var storedPrev = (byte[])reader["prev_hash"];
            var storedHash = (byte[])reader["hash"];
            var expected = ComputeHash(record, previous);
            if (!CryptographicOperations.FixedTimeEquals(storedPrev, previous) || !CryptographicOperations.FixedTimeEquals(storedHash, expected))
            {
                return Result.Failure<long>(new OperationError("storage.audit_tampered", $"Audit chain broken at sequence {sequence}."));
            }

            previous = storedHash;
            expectedSequence++;
        }

        return Result.Success(expectedSequence - 1);
    }

    private (long Sequence, byte[] Hash) ReadHead(SqliteTransaction tx)
    {
        using var cmd = _connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT sequence, hash FROM audit_log ORDER BY sequence DESC LIMIT 1;";
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? (reader.GetInt64(0), (byte[])reader["hash"]) : (0L, Genesis);
    }

    // Length-prefixed fields make the encoding unambiguous (no field can bleed into the next).
    internal static byte[] ComputeHash(AuditRecord r, byte[] previous)
    {
        using var ms = new System.IO.MemoryStream();
        using (var w = new System.IO.BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(previous);
            w.Write(r.SchemaVersion);
            w.Write(r.Sequence);
            WriteString(w, r.AuditId.ToString("D"));
            WriteString(w, r.OccurredAtUtc.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
            WriteString(w, r.Actor);
            WriteString(w, r.Action);
            WriteString(w, r.Target);
            w.Write((int)r.Outcome);
            WriteString(w, r.Reason);
            WriteString(w, r.CorrelationId?.ToString("D"));
        }

        return SHA256.HashData(ms.ToArray());
    }

    private static void WriteString(System.IO.BinaryWriter w, string? value)
    {
        if (value is null)
        {
            w.Write(-1);
            return;
        }

        var bytes = Encoding.UTF8.GetBytes(value);
        w.Write(bytes.Length);
        w.Write(bytes);
    }
}
