using System.Collections.Generic;

namespace Matter.Storage;

/// <summary>The production schema. Never edit an applied migration; add a new one.</summary>
public static class Schema
{
    public static IReadOnlyList<Migration> All { get; } =
    [
        new Migration(
            1,
            "Audit log",
            """
            CREATE TABLE audit_log (
                sequence      INTEGER PRIMARY KEY,
                audit_id      TEXT NOT NULL UNIQUE,
                occurred_utc  TEXT NOT NULL,
                actor         TEXT NOT NULL,
                action        TEXT NOT NULL,
                target        TEXT,
                outcome       INTEGER NOT NULL CHECK (outcome IN (0, 1, 2)),
                reason        TEXT,
                correlation_id TEXT,
                prev_hash     BLOB NOT NULL,
                hash          BLOB NOT NULL
            ) STRICT;
            CREATE TRIGGER audit_log_no_update BEFORE UPDATE ON audit_log BEGIN SELECT RAISE(ABORT, 'audit_log is append-only'); END;
            CREATE TRIGGER audit_log_no_delete BEFORE DELETE ON audit_log BEGIN SELECT RAISE(ABORT, 'audit_log is append-only'); END;
            """),
        new Migration(
            2,
            "Telemetry events and collector checkpoints",
            """
            CREATE TABLE telemetry_event (
                id              INTEGER PRIMARY KEY AUTOINCREMENT,
                event_id        TEXT NOT NULL UNIQUE,
                dedup_key       TEXT NOT NULL UNIQUE,
                collector_id    TEXT NOT NULL,
                collector_epoch TEXT NOT NULL,
                sequence        INTEGER NOT NULL,
                source_time_utc TEXT NOT NULL,
                collected_utc   TEXT NOT NULL,
                kind            TEXT NOT NULL,
                notes           INTEGER NOT NULL,
                processed_utc   TEXT NOT NULL,
                schema_version  INTEGER NOT NULL,
                payload_json    TEXT NOT NULL
            ) STRICT;
            CREATE INDEX telemetry_event_source_time ON telemetry_event (source_time_utc);
            CREATE TABLE collector_checkpoint (
                key         TEXT PRIMARY KEY,
                value       INTEGER NOT NULL,
                updated_utc TEXT NOT NULL
            ) STRICT;
            """),
    ];
}
