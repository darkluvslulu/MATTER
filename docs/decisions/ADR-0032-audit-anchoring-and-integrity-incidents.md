# ADR-0032: Audit anchoring and integrity incident handling

- Status: Proposed (design only; nothing implemented). Unresolved decisions D-2, D-5 and D-7 need approval.
- Date: 2026-12-09

## Context

ADR-0021 records that the audit chain is tamper-evident only: newest rows can be truncated and a full chain rebuilt by anyone who can write the file. Alert history inherits this unless an anchor outside the database exists.

## Decision (proposed)

1. Periodically record the chain head (sequence and hash) at a second location with different permissions: first the Windows Event Log and a separate file; later optionally a TPM-backed monotonic counter. Start-up and scheduled verification compare the chain with the newest anchor and report truncation or rollback.
2. Anchor interval and exposure window are configuration; every Escalated, and every High or Critical closure, forces an anchor.
3. Claims are limited to: detects truncation and rollback by an attacker who cannot also rewrite the anchors. Not claimed: protection against an administrator who controls both locations, or who stops the service.
4. On verification failure the system enters an Untrusted integrity state: ingestion continues with alerts flagged, human transitions are refused until an administrator starts a new audit segment that references the broken head through the admin channel. This requires segment support in the audit store (an M2 change).
5. Corrupt databases are renamed aside, never deleted.

## Alternatives considered

Off-device anchoring by default (violates no-default-outbound; remains an explicit optional feature later). Silent self-repair (destroys evidence). Refusing all operation after a failure (turns a tamper into a denial of service).

## Consequences

Anchors add a small write cost and a Windows-only component that cannot be tested locally. The residual risk under administrator compromise remains and is documented.
