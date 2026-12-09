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
    ];
}
