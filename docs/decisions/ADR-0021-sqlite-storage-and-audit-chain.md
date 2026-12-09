# ADR-0021: SQLite storage, migrations and tamper-evident audit log

- Status: Accepted (first production dependency)
- Date: 2026-12-09

## Context

MATTER needs local, offline persistence with transactional safety, schema versioning and an audit trail for privileged decisions (ADR-0003 local-first, ADR-0013 no hidden telemetry). Persistence is a security boundary: corruption or tampering must be detected, not silently tolerated.

## Decision

1. Use `Microsoft.Data.Sqlite` 10.0.16 (MIT) with its bundled `SQLitePCLRaw` native SQLite (Apache-2.0 wrapper packages; SQLite itself is public domain). It matches the .NET 10 LTS line. NuGet audit reported no known vulnerabilities on 2026-12-09. The package has no telemetry. Versions are pinned centrally and lock files are committed.
2. `Matter.Storage` is the only project that references SQLite. `Matter.Contracts` and `Matter.Core` stay dependency-free.
3. Connections: pooling off, `foreign_keys=ON`, `trusted_schema=OFF`, `synchronous=FULL`, WAL journal for file databases, `PRAGMA integrity_check` on open. Any failure returns a `Result` failure; the connection is disposed and not returned.
4. Migrations are forward-only, contiguous from 1, each in its own transaction, with a SHA-256 checksum recorded per applied step. The runner refuses: a database newer than the build (no silent downgrade), an edited applied migration, gaps, and malformed lists. Failures expose only the SQLite error code, not statement text.
5. The audit log is append-only (triggers block UPDATE and DELETE) and hash-chained: each row's SHA-256 covers a length-prefixed encoding of its fields plus the previous hash. `Verify` detects edits, mid-chain deletions, reordering and gaps. The store assigns sequence numbers; callers cannot.

## Known limitations (stated, not hidden)

- The chain is tamper-evident, not tamper-proof. An attacker who can write the database file can drop the triggers and rebuild a consistent chain, and can truncate newest rows undetected (covered by a test that documents this). Mitigation to design: anchor the chain head outside the database (for example a signed checkpoint stored with different permissions, or in the Windows event log) and protect the file with ACLs owned by the service account.
- Retention is not implemented. Audit rows are never deleted by design; retention for events and detections, and an archive policy for audit rows, are still to be decided.
- Database file encryption is not provided. Whether to use SQLCipher or rely on OS protection (ACLs, BitLocker) needs its own decision and dependency review.
- Windows behaviour (file ACLs, locking, antivirus interference) has not been tested; tests run on Linux and in CI on Windows once merged.

## Alternatives considered

LiteDB or another embedded store (smaller ecosystem for integrity tooling); Entity Framework Core (heavier dependency and hides SQL that must be reviewed); raw `System.Data.SQLite` (less aligned with Microsoft's .NET 10 support).
