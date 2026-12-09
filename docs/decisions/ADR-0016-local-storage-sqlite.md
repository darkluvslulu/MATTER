# ADR-0016: Local storage: SQLite

- Status: Proposed
- Date: 2026-12-09

## Context

Events, verdict cache, quarantine metadata and policy state need durable, queryable, crash-safe storage.

## Decision

Use SQLite via Microsoft.Data.Sqlite (10.0.x line to align with .NET 10 LTS) in WAL mode, owned and ACL-protected by the service. Event and audit tables use a hash-chain so tampering is detectable (not preventable). All queries are parameterised. Corruption detection on open triggers backup restore or rebuild with a visible health event. Database encryption (SQLCipher or application-level) is deferred pending key-management design (SYS-010).

## Alternatives considered

LiteDB/embedded KV (smaller ecosystem for ad-hoc analysis); ESE (Windows-only, less accessible); flat files (no transactions).

## Consequences and risks

Admin or SYSTEM can modify the database; chain verification detects it after the fact.
