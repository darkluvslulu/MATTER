# ADR-0029: Alert persistence in Matter.Storage

- Status: Proposed (design only; nothing implemented)
- Date: 2026-12-09

## Context

M5 alerts exist only in memory, use a per-run id that collides after restart, and accept any non-blank actor string. Alerts need durability, an attributable history and atomicity with the audit chain (ADR-0021).

## Decision

1. Persist alerts in the existing SQLite file through `Matter.Storage` (the only SQLite-referencing project) with forward-only migration 3. No new production dependency.
2. Alert ids are GUIDs created by the store; a separate monotonic `sequence` orders alerts. A persisted `AlertRecord` contract lives in `Matter.Contracts`, not the M5 `Alert` type.
3. One live alert per (rule id, dedup key), enforced by a partial unique index. Recurrence rules are specified in the design document section 3.2.
4. Evidence is canonical, versioned, size-capped JSON with a stored SHA-256, validated on every read. Raw telemetry is referenced by event id, not copied.
5. Alert create, merge-with-escalation, transition, retention purge and the detection checkpoint each commit in a single `BEGIN IMMEDIATE` transaction together with their audit record and outbox rows. This needs an additive `AuditStore` overload that appends within a caller's transaction.
6. Each lifecycle write stores a seal (hash of sealed alert fields) and embeds it in the audit record target, binding the row to the chain. Volatile counters are not sealed and are documented as not tamper-evident.
7. One writer component owns a dedicated write connection; readers use separate read connections. Optimistic concurrency by `row_version`; idempotency by `request_id`.
8. Live alerts are never removed by retention or age. Closed alerts are purged oldest first under count, byte and age caps, with an audit record per purge.

## Alternatives considered

A separate alert database (loses atomicity with the audit chain). A second hash chain for alerts (two integrity stories, still not atomic with the first). Persisting the M5 type directly (couples storage format to engine internals). Auditing every merge (lets a noisy rule dominate the permanent log).

## Consequences

Audit rows grow permanently (ADR-0021); an archive policy is required before release. M2 code changes (additive). Atomicity guarantees cover crashes, not an attacker who can rewrite the file. Evidence containing paths is personal data and stays local.

## Open items

D-1, D-3, D-4, D-5, D-9, D-11 in the design document.
