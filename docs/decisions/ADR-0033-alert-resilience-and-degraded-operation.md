# ADR-0033: Alert resilience and degraded operation

- Status: Proposed (design only; nothing implemented)
- Date: 2026-12-09

## Context

No delivery or storage failure may silently destroy an alert, yet the process cannot store what it cannot write.

## Decision

1. Guarantee loss is never silent, not that loss never happens. Candidates go to a bounded in-memory queue, then a bounded emergency spool file, then are dropped lowest severity and oldest first with persisted counters and a recovery summary record. Health becomes Unavailable or Critical accordingly.
2. Disk watermarks: telemetry and optional sinks are shed first; alerts and audit keep a reserve. `SQLITE_FULL` rolls back and routes the candidate to the outage path.
3. Corruption renames the file aside and starts a new database; integrity failure follows ADR-0032.
4. Restart resumes from the detection checkpoint and the outbox. Replay is idempotent.
5. Clock safeguards: ordering by sequence, boot id and monotonic time stored with transitions; large forward jumps pause retention and suppression expiry until confirmed; backward jumps never extend anything.
6. All inputs from pipes and storage are validated with explicit size limits; invalid input is counted and, on privileged paths, audited as Denied.

## Alternatives considered

Blocking detection when storage is unavailable (turns a storage fault into a blind spot). Unbounded memory queues (memory exhaustion by flood). Deleting a corrupt database (destroys evidence).

## Consequences

Rule state and the process table are in memory, so alerts that need pre-restart correlation can be missed after a restart; replay narrows but does not remove this. Spool files are another sensitive artefact needing the same ACL as the database.
