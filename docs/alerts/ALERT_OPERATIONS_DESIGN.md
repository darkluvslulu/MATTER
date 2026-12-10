# Alert Operations Foundation (Milestone 6): design

Status: proposed design only. Nothing in this document is implemented. No branch, commit or repository setting has been changed to produce it. Target location after approval: `docs/alerts/`. Proposed ADRs: 0029 to 0034.

Inputs inspected: branch `feature/m5-detection-engine` at `ad90b99` (stacked on M4 `78d0d7e`, M3 `bd4bca9`, M2 branch, M1 branch; PRs #4 to #9 open and unmerged), `src/Matter.Storage` (M2/M3), `src/Matter.Detection` (M5), ADR-0012, 0013, 0014, 0015, 0021 and the performance requirements.

## 1. What exists today, and what the design must respect

| Fact (verified in the repository) | Consequence for M6 |
|---|---|
| `Matter.Storage` is the only project that references SQLite (ADR-0021). One database file, WAL, `synchronous=FULL`, pooling off, `foreign_keys=ON`, `trusted_schema=OFF`, full `integrity_check` on open. | Alert persistence belongs in `Matter.Storage` as a new forward-only migration (number 3). No new production dependency is needed. |
| `audit_log` is append-only (UPDATE and DELETE triggers) and SHA-256 hash-chained. `AuditStore.Append` opens its own transaction on the connection and assigns the sequence. Fields: actor (at most 184), action (dotted lowercase, at most 64), target (at most 2048), reason (at most 256), outcome Succeeded, Denied or Failed. | The audit chain lives in the same file as alerts, so atomic commit is possible, but `Append` cannot be called inside a caller's transaction today. An additive overload is required (a change to M2 code, needs approval; section 3.4). |
| ADR-0021 states that tail truncation, and rebuilding a consistent chain by anyone who can write the file, are not detected. A test documents the truncation gap. | The M6 tamper claims must be limited accordingly. An anchor design is proposed (ADR-0032) and is not implemented. |
| `TelemetryStore` serialises writes with `lock(connection)` on the shared connection, caps rows (default 1,000,000), and uses `INSERT OR IGNORE` on a dedup key. | The alert writer must not share that lock casually. One writer discipline is specified in section 3.6. |
| M5 `AlertManager`: in memory only; `AlertId = "ALERT-{sequence:D8}"` from a per-run counter; states Open, Acknowledged, Dismissed, Resolved, Expired; the actor is any non-blank string up to 128 characters; transitions are Open to Acknowledged, Dismissed or Resolved; Acknowledged to Dismissed or Resolved; Dismissed or Resolved back to Open. | Alert ids collide after a restart, the actor is unauthenticated, and the state set differs from the M6 request. M6 needs a durable id scheme, an authenticated actor and a new state machine. M5 behaviour (including the 7-day auto-expiry of open alerts) changes; see section 3.3. |
| No service host, IPC project, UI or notification code exists. ADR-0015 proposes named pipes with ACLs, accepted but unbuilt. | Anything about IPC, notifications or a service is a contract and test design now, not a feature. Windows-only parts cannot be executed locally. |
| `Matter.Detection` references no network assembly and a test enforces it. | Any remote delivery must live in a separate assembly so that guarantee survives. |

## 2. Architecture

```
                      (existing, M3 to M5)
 collectors -> telemetry pipeline -> TelemetryStore -> ProcessIntelligenceSink -> DetectionSink -> DetectionEngine
                                                                                                      |
                                                                                           AlertCandidate (new boundary)
 =============================================================================================================
                      (proposed, M6)                                                                  v
                                                                                        +---------------------------+
                                                                                        |   AlertService (domain)   |
                                                                                        |  - dedup identity         |
                                                                                        |  - state machine          |
                                                                                        |  - authorisation policy   |
                                                                                        +-------------+-------------+
                                                                                                      | one transaction
                                                                                                      v
        +------------------ Matter.Storage (SQLite, one file, one writer) --------------------------------+
        | alert | alert_event_ref | alert_transition | delivery_outbox | audit_log(chain) | detection_ckpt  |
        +---------------------------------------------+----------------------------+----------------------+
                                                      |                            |
                              committed outbox rows   |                            | chain head
                                                      v                            v
                                          +-------------------+          +--------------------+
                                          | DeliveryDispatcher|          | AnchorWriter       |
                                          +----+----+----+----+          | (second location)  |
                                               |    |    |               +--------------------+
              +--------------------------------+    |    +-----------------------+
              v                                     v                            v
     LocalSubscription (hint)        IPC read/command pipes (ADR-0015)   Notification sink (UI session)
     cursor-based, bounded           authenticated, OS-derived identity   minimal text, no actions
                                                                           (future, off by default)
                                                                           RemoteSink: separate assembly
```

Principles: the database is the only record of truth; sinks receive projections after commit; a sink can never write alert state; every state change is attributable to an authenticated principal and audited in the same transaction; nothing in this path acts on a system (no response, ADR-0022).

Proposed projects (not yet created):

| Project | Role | References |
|---|---|---|
| `Matter.Contracts` (extended) | Versioned persisted `AlertRecord`, `AlertTransitionRecord`, `AlertView` DTOs and validators, following the `AuditRecord` pattern | none |
| `Matter.Alerts` | State machine, authorisation policy, `AlertService`, dispatcher, sink abstraction, in-process subscriptions. No SQLite. | Contracts, Core, Detection |
| `Matter.Storage` (extended) | Migration 3, `AlertRepository`, outbox, anchor store, additive `AuditStore` overload | Contracts, Core |
| `Matter.Alerts.Tests` | Unit, contract and fault tests | |
| `Matter.Benchmarks` | Console harness (section in ALERT_BENCHMARK_PLAN.md) | |
| `Matter.Delivery.Remote` (later, separate ADR) | The only assembly allowed to reference network types | |

The persisted record is a contract in `Matter.Contracts`, not the M5 `Alert` type, so the storage format does not change when the engine's internal types do. The engine produces an `AlertCandidate` (finding, provenance, subject, evidence) and `AlertService` decides whether it creates, merges or is suppressed.

## 3. Alert persistence (area A)

### 3.1 Identity

- `alert_id`: a GUID (version 7, created by the store, never by the engine or a caller). Durable across restarts, unique, unguessable enough that references are not enumerable by accident. Not a security control.
- `sequence`: monotonically increasing integer assigned in the writer transaction. Used for ordering, subscription cursors and gap detection. Time is never used for ordering.
- Display id (`ALERT-00000042`) is derived from `sequence` for humans only.
- The M5 per-run id is discarded.

### 3.2 Deduplication identity

`dedup_identity = (rule_id, dedup_key)`, with the rule id and key length-prefixed when hashed so one cannot bleed into the other. There is at most one live alert per identity, enforced by a partial unique index, not just by application logic.

Recurrence rules (all decisions here are defaults needing approval, D-4):

| Existing alert for the identity | New candidate arrives | Result |
|---|---|---|
| Live (New, Acknowledged, Investigating, Escalated, Reopened) | any | Merge: occurrences and last seen rise, evidence refs are added up to the cap, severity and confidence only rise. State is unchanged. |
| Suppressed, not expired | any | Count in `suppressed_occurrences`; no new alert, no delivery. |
| Dismissed or Resolved, last seen within the dedup window | any | Count in `suppressed_occurrences`; no state change. The alert is not silently reopened. |
| Dismissed or Resolved, outside the window | any | New alert with `previous_alert_id` set (a recurrence). The closed alert is not mutated. |
| none | any | New alert. |

A recurrence is never allowed to reset a human decision silently; an analyst can see recurrence counts and choose Reopen.

Merge semantics are the same as M5. Replays are idempotent: `alert_event_ref (alert_id, event_id)` is unique, so re-evaluating the same telemetry event adds nothing.

### 3.3 Schema (migration 3, forward-only, `STRICT` tables)

```
alert
  alert_id TEXT PK, sequence INTEGER UNIQUE NOT NULL,
  rule_id, rule_version, rule_fingerprint, rule_maturity,
  dedup_identity BLOB NOT NULL,               -- SHA-256 of length-prefixed (rule_id, dedup_key)
  dedup_key TEXT NOT NULL,
  state TEXT NOT NULL CHECK (state IN (...eight states...)),
  severity INT, confidence INT, score INT,
  summary TEXT, evidence_schema INT, evidence_json TEXT, evidence_sha256 BLOB,
  data_quality_json TEXT, provenance_json TEXT, includes_synthetic INT,
  subject_pid INT NULL, subject_start_utc TEXT NULL,
  first_seen_utc, last_seen_utc, occurrences INT, suppressed_occurrences INT,
  suppressed_until_utc TEXT NULL, previous_alert_id TEXT NULL,
  created_utc, updated_utc, row_version INT NOT NULL,
  seal BLOB NOT NULL                          -- see 3.5
  UNIQUE INDEX alert_live_identity ON alert(dedup_identity) WHERE state IN ('New','Acknowledged','Investigating','Escalated','Reopened','Suppressed')
  INDEX alert_state_sequence, alert_severity_state, alert_last_seen

alert_event_ref (alert_id, event_id, PRIMARY KEY(alert_id, event_id))   -- cap 8 per alert (M5 provenance bound)
  no foreign key to telemetry_event: telemetry retention may remove events; the reference stays as a historical identifier

alert_transition (append-only, UPDATE blocked by trigger)
  transition_id INTEGER PK, alert_id FK, alert_seq INT, request_id TEXT UNIQUE,
  from_state, to_state, actor_id TEXT, actor_role TEXT, reason_code TEXT, note TEXT,
  occurred_utc, boot_id TEXT, monotonic_ms INT, expected_version INT, resulting_version INT,
  audit_sequence INT NOT NULL                  -- the audit_log row written in the same transaction

delivery_outbox (section ALERT_DELIVERY_ARCHITECTURE.md)
detection_checkpoint (stream_id PK, last_telemetry_id INT, updated_utc)   -- see 3.7
alert_overflow (rule_id, window_start_utc, dropped_count, max_severity)
audit_anchor (anchor_id PK, audit_sequence, chain_head BLOB, created_utc, location, mac BLOB NULL)
```

Reasoning behind choices: STRICT tables and CHECK constraints stop a type-confused or garbage state from being written by a buggy caller; the partial unique index makes the one-live-alert invariant a database fact; the transition table stores the actor and audit link so the history can be rebuilt from the database alone; times are stored as ISO 8601 UTC text to match existing tables.

M5 mapping: Open is renamed New. Acknowledged, Dismissed and Resolved keep their meaning. Expired is removed as a state (live alerts are never auto-expired; see 3.8). Investigating, Reopened, Suppressed and Escalated are new. M5's Dismissed-to-Open and Resolved-to-Open become the manual Reopened transition.

### 3.4 Evidence representation

- Canonical JSON (fixed property order, no insignificant whitespace, UTC times in one format), version number in `evidence_schema`, hard cap 64 KiB per alert (M5's own limits of 16 items, 8 facts and 512 characters give a theoretical maximum near that size; the cap is enforced again on write).
- `evidence_sha256` is stored with the row and feeds the seal. A reader validates the JSON on every read, because stored JSON is untrusted (the same stance as `TelemetryStore`).
- Evidence refers to telemetry by event id and does not copy raw telemetry. The telemetry rows can age out; the alert keeps the facts the rule cited. A reader must treat a missing event as "no longer retained".
- Evidence contains file paths and process names, which can identify a person. It stays local, is excluded from notifications and from any remote payload unless a field is opted in, and is covered by retention.
- Unknown newer `evidence_schema` versions are shown as "unreadable evidence, schema N" and never guessed at.

### 3.5 Binding alerts to the audit chain (sealing)

The audit record has no payload field, so alert content cannot be hashed into the chain directly. Proposal: each lifecycle write computes `seal = SHA-256(canonical(alert_id, row_version, state, severity, confidence, score, rule_id, rule_version, rule_fingerprint, dedup_identity, evidence_sha256, provenance_sha256))` and records it in the audit `target` as `alert/{alert_id}#{row_version}@{seal_hex}` (well inside the 2048 limit; the audit `action` is `alert.created`, `alert.transition`, and so on; the `reason` carries the reason code, at most 256 characters). Verification recomputes the seal from the row and compares it with the seal in the latest audit record for that alert. Effects:

- An edit to a sealed field without a matching audit record is detected as long as the chain itself is intact.
- Volatile fields (`occurrences`, `last_seen_utc`, `suppressed_occurrences`) are excluded because merges are not audited (auditing every merge would let a noisy rule dominate the append-only log). They are therefore not tamper-evident, and the documents say so.
- This does not defeat an attacker who can rewrite both the row and the chain (section 3.9).

### 3.6 Transaction boundaries and concurrency

Every lifecycle write is one `BEGIN IMMEDIATE` transaction:

| Operation | Contents of the single transaction |
|---|---|
| Create alert | alert row (+ event refs), `alert.created` audit record, outbox rows for enabled sinks, detection checkpoint advance |
| Merge | alert counters and event refs, checkpoint advance. No audit record, no outbox row unless severity or confidence rose (then outbox row for the new version). |
| Transition | version check, alert row update and seal, transition row, audit record, outbox rows |
| Suppress expiry (system) | same as transition, actor `system.suppression_expiry` |
| Retention purge | rows removed, one audit record summarising counts and sequence range |
| Anchor | read of chain head, anchor row (and external write after commit) |

Atomic audit and state change are feasible because both live in one SQLite file. Two things must change in M2 for it: `AuditStore` needs an overload that appends within a caller-supplied transaction (additive; the existing method stays), and the audit head read must happen inside `BEGIN IMMEDIATE` so concurrent appenders are serialised. If either failed to commit, both roll back, which is the required behaviour: a state change without an audit record must not exist.

Concurrency model:

- One writer component owns a dedicated write connection and a bounded queue; all lifecycle writes are serialised through it. SQLite allows one writer anyway; making that explicit avoids `SQLITE_BUSY` storms and keeps audit chain order equal to commit order.
- Readers use separate read-only connections (WAL gives snapshot reads), including IPC list queries, so a slow UI query cannot block alert creation.
- Optimistic concurrency: every transition request carries `expected_version`. A mismatch returns `Conflict` with the current version, changes nothing and writes no audit record (a denied attempt is audited separately, see D).
- Idempotency: every request carries a client `request_id`, unique in `alert_transition`. A retried request returns the original result and does not apply twice. This also defeats replay of a captured request (the IPC layer additionally binds requests to the connection and a freshness window; ALERT_DELIVERY_ARCHITECTURE.md).
- Writer queue capacity is fixed. Candidate alerts have priority over bulk work; when it is full the overflow path (section 5) applies.
- Whether the writer connection should be shared with `TelemetryStore` is an open question (D-9): sharing keeps one lock but couples alert latency to telemetry batches; separate connections need a measured `busy_timeout` policy. The benchmark plan includes a workload that decides this with data.

### 3.7 Recovery behaviour

Start-up sequence:

1. Open the database (existing path: pragmas, migration check, `integrity_check`). Failure follows the corruption policy (section 5).
2. Verify the audit chain. A full verify is linear in the number of rows. Proposal: verify fully on start while the log is small, then verify incrementally from the last verified anchor and run a full verify on a schedule and on demand (D-6; cost is measured in the benchmark plan).
3. Compare the chain with the newest anchor (truncation and rollback check, ADR-0032).
4. Verify seals of live alerts and of alerts changed since the last verified point.
5. Reset outbox rows left `InFlight` to `Pending` (delivery is at-least-once; sinks must tolerate a duplicate by `delivery_id`).
6. Sweep expired suppressions through the normal transition path.
7. Resume detection from `detection_checkpoint`. The telemetry store already holds events that were written before the detection step, so events between the checkpoint and the end of the store are re-evaluated; re-evaluation is idempotent through the event refs and the identity index. Limits: the in-memory process table and rule state are lost on restart, so the first minutes after a restart can miss correlations that needed earlier events, and telemetry retention can remove events before replay. Replay should start `max rule window` before the checkpoint to rebuild rule state; this is a design intent to be tested, not a guarantee.

Crash safety comes from SQLite transactions: an interrupted transaction rolls back wholesale, so no alert exists without its audit record and outbox rows.

### 3.8 Retention

- Live alerts (New, Acknowledged, Investigating, Escalated, Reopened, Suppressed) are never deleted by retention. M5's 7-day auto-expiry of open alerts is dropped, because quietly removing an unreviewed alert contradicts the requirement that nothing destroys an alert silently. If there are too many live alerts, the overflow path counts and surfaces the problem instead (section 5).
- Resolved and Dismissed alerts are kept for a configurable period (hypothesis: 180 days) and capped by count (hypothesis: 100,000 rows) and by evidence bytes; the oldest closed alerts go first. Each purge writes one audit record with counts and the range.
- Transitions follow their alert. Outbox rows are removed after delivery plus a short grace period; dead-lettered rows are kept until the alert is purged.
- Audit rows are never deleted (ADR-0021 and the design principle that the chain only grows). That makes unbounded audit growth the main long-term storage risk of this design. Every transition writes about 300 to 600 bytes, so a busy machine produces a modest but permanent log. An archive-and-reseed policy (close a segment with a signed head, start a new chain that references it) needs its own decision (D-5).
- Retention is driven by wall-clock time, so it is guarded against clock changes (section 5).

### 3.9 Tampering, truncation, rollback and privileged local access

Assume the database sits in a protected machine-wide directory with an ACL limiting writes to SYSTEM and administrators (to be designed with the service installer; the repository has no installer today).

| Attacker | Can they alter alerts or history? | What MATTER detects today (M2) | What this design adds | Residual risk |
|---|---|---|---|---|
| Standard-user malware, no write access to the file | Cannot write the file. Can try the (future) user pipe. | n/a | Pipe policy: the user pipe cannot make privileged changes (ADR-0015) | Same-user malware can read what the user pipe exposes |
| Standard-user malware that can write the file (bad ACL) | Yes | Chain break on edited or deleted mid-chain audit rows | Seals catch edited alert rows if the chain is intact; triggers block UPDATE and DELETE on audit and transitions | Tail truncation and wholesale replacement not detected without anchors |
| Administrator malware | Yes: can drop triggers, rewrite rows, rebuild a consistent chain, delete newest rows, restore an older copy of the file, stop the service | Nothing against a full rebuild; ADR-0021 says so | Anchors in a second location and a start-up comparison detect truncation or rollback that does not also rewrite the anchors. A TPM-backed counter (Phase 2) could detect rollback even when the attacker controls the filesystem. | An administrator who can also rewrite the anchors, or who simply stops MATTER, defeats everything here. MATTER cannot protect itself against administrator-level compromise and must not claim to. |
| SYSTEM or kernel-level malware | Yes, including intercepting the service | none | none | Out of scope; there is no kernel component (ADR-0005) |
| Attacker with offline disk access | Yes | none | Anchors in the event log do not help. Optional: user-held head hash exported out of band. | File-level encryption is not provided (ADR-0021 leaves it open) |

Claim boundaries: the audit chain and seals are tamper-evidence against non-privileged and clumsy tampering. Truncation detection requires anchors, which do not exist yet. Rollback of the whole file to an earlier state is detected only if an anchor with a later head survives elsewhere. None of this makes alert history tamper-proof.

## 4. Lifecycle

Defined fully in `ALERT_STATE_MACHINE.md`. Summary: eight states, a closed transition table, role-based authority with the actor taken from the authenticated channel, required reason codes, optimistic concurrency, and one transition table that is also the history.

## 5. Safety and resilience (area D)

Principle: loss is never silent. The design guarantees that an alert is either durably stored, or (if it cannot be) that its loss is counted, visible as a critical health condition and recorded once the store recovers. It does not promise zero loss when memory and disk are both exhausted.

| Condition | Behaviour | Never allowed | Test |
|---|---|---|---|
| Database unavailable (open failure, locked, disk gone) | Candidates go to a bounded in-memory pending queue (fixed capacity, priority by severity then age), then to a bounded emergency spool file in a separate directory if writable. Health becomes Unavailable. The writer retries with backoff and drains in sequence order when the store returns. Alert dedup is applied again at drain. | Unbounded memory growth; dropping the newest high-severity alert to keep an old low-severity one | Fault injection: simulated open failure; flood during outage; drain order |
| Both queue and spool full | Lowest severity and oldest candidates are dropped first. Every drop increments `alert_overflow` (in memory, and persisted when possible) with count and highest severity dropped. A single recovery summary record is written. Health Critical. | Silent drop; counter reset on restart without a record | Overflow test with assertions on counters and the recovery record |
| Database corruption (`integrity_check` fails, malformed rows) | Fail closed for writes to the damaged file. The file is renamed aside (`*.corrupt-{time}`), never deleted, and a new database is created; the event is audited in the new chain and reported as Critical. Prior history stays on disk for forensic review. Reads of the damaged file are offered read-only, with a banner. | Silent repair; deleting the damaged file; continuing to write into a file that failed its check | Corruption fixtures (truncated page, bad header) |
| Audit verification failure at start or on schedule | Mark integrity state Untrusted and surface a Critical health item. Alert ingestion continues (new alerts are recorded and flagged `integrity_untrusted_epoch`). Human state transitions are refused until an administrator, through the admin channel, acknowledges the incident, which starts a new audit segment that references the broken head (needs an M2 change, D-7). Read access continues. | Pretending the chain is valid; continuing to accept transitions as if audited; auto-repairing the chain | Tamper fixtures: edited row, deleted row, truncated tail with and without anchor |
| Disk exhaustion | Watermarks: warn at 15 percent free, shed at 8 percent, hard at 2 percent or `SQLITE_FULL`. Shedding order: stop optional sinks and telemetry writes first (telemetry has its own cap), purge eligible closed alerts and expired outbox rows, then keep only alerts and audit. A write failing with `SQLITE_FULL` rolls back and the candidate follows the unavailable-database path. A reserve is kept for audit. | Letting telemetry starve alert and audit writes; deleting live alerts or audit rows to make room | `PRAGMA max_page_count` fault injection (deterministic); small-volume run on the reference machine |
| Duplicate alerts | The partial unique index and event-ref uniqueness make duplicates impossible by construction; a violation is treated as a merge. Redelivery of the same telemetry batch is harmless. | Two live alerts for one identity | Concurrency test with many writers; replay test |
| Concurrent transitions | Compare-and-set on `row_version`; the loser gets `Conflict`. Same `request_id` returns the original result. | Lost update; two transitions both applied from the same version | N-thread race test; property test over random schedules |
| Interrupted transaction (process kill, power loss) | SQLite rolls back; start-up recovery as in 3.7. At-least-once delivery. | An alert row without audit or outbox rows; an audit row without its alert change | Crash harness: kill the process at random points, then check invariants |
| Sink failure | Alert is already committed. The outbox row records the attempt, backs off with a cap and jitter, and after the maximum attempts becomes `DeadLetter` and stays visible. Other sinks are unaffected. The alert remains in the persisted store and in any IPC list. | Rolling back or removing an alert because a sink failed; retrying without bound; one sink blocking another | Fake failing, slow and throwing sinks |
| Process restart | Section 3.7. In-flight deliveries retried. Subscribers resume from their cursor. | Re-notifying the user for every historical alert on each restart (cursor and `Delivered` state prevent it) | Restart tests |
| Clock changes | Ordering uses `sequence`. Each transition also stores a boot id and monotonic milliseconds. Backward jump: warn, do not extend suppressions or rewind anything. Forward jump above a threshold (hypothesis: 24 hours): do not run retention purge or suppression expiry until an administrator confirms or monotonic time catches up; audit the jump. Dedup windows use event time (M5). | Letting an attacker expire suppressions or trigger retention purge by moving the clock forward | `TimeProvider` fake with jumps both ways |
| Invalid or untrusted input | Validators at every boundary: IPC messages are length-prefixed, size-capped and schema-checked; free text is length-limited, control and bidirectional characters are rejected or stripped before display; stored JSON is re-validated on read; unknown enum values and newer schemas are refused, not coerced. Invalid input is counted and, for privileged paths, audited as Denied. | Parsing untrusted JSON without limits; rendering raw strings in notifications | Fuzz and boundary tests |

## 6. Interaction with the detection engine

`DetectionSink` currently calls `Evaluate`, which writes to the in-memory `AlertManager`. M6 introduces a seam (an `IAlertRepository` or a sink interface in the engine) so the engine hands candidates to `AlertService`, and the in-memory manager remains as a test double and a cache. That is a change to M5 code and is part of the implementation plan, not something done now. The engine's safety invariant is unchanged: a rule cannot act, and alerts are not proof of compromise. Alert text keeps the `Interpretation` statement and the experimental label. Alerts raised by synthetic telemetry carry `includes_synthetic` and are visibly marked.

## 7. Security analysis

See the threat table in `ALERT_DELIVERY_ARCHITECTURE.md` section 7 (delivery and IPC) and section 3.9 above (storage). Cross-cutting threats are listed in the next table.

| Threat | Vector | Mitigation in design | Residual |
|---|---|---|---|
| Forged alert records | A local process injects rows, or sends a fake candidate to the writer | Only the in-process engine can create alerts (no create command on any pipe); candidate validation; seals and audit records; ACL on the file | Admin-level attacker can forge consistent rows |
| Alert tampering | Edit severity or state in the file | Triggers, seals, audit chain, transition history | Volatile counters unsealed; admin attacker |
| Audit-log truncation | Delete newest rows | Anchors compared at start and on a schedule (not yet built) | Window between anchors; attacker who rewrites anchors |
| Replay | Resend a captured transition or delivery | `request_id` uniqueness, expected version, connection-bound IPC and freshness; delivery ids and timestamps for remote receivers | Receiver must enforce its side |
| Privilege escalation | User pipe used to perform admin transitions | Role from OS identity; role checks in the service, never in the UI; admin pipe separate (ADR-0015); every denied attempt audited | Flaws in the future IPC implementation |
| IPC impersonation | Another process creates the pipe first or connects as someone else | Service creates the pipe with an explicit DACL and `FirstPipeInstance`; client identity read from the connection; clients verify the server identity (owner SID) before trusting data | Windows-only; untested locally |
| Notification spoofing | Fake toast that resembles MATTER, or a toast with attacker-controlled text | Notification text from a fixed template plus rule title (never evidence); no action buttons that change state; the alert list in the app is authoritative; app identity set on the toast | A user can still be fooled by a lookalike app |
| Storage exhaustion | Alert flood from a noisy rule or synthetic input | Per-rule rate caps and dedup, overflow aggregation, live-alert and byte caps, watermarks, per-rule quarantine from M5 | An attacker able to cause many distinct alert identities still fills quotas; the result is visible health degradation, not silent loss |
| Malicious sink implementation | A sink returns false success, blocks, throws, re-enters, leaks data | Sinks compiled in only (no plugin loading in this milestone); fixed timeout and concurrency; sinks get a read-only projection and cannot call the writer; a sink-declared data class bounds fields | In-process sink code is trusted code; review is the control |
| Denial of service | Slow readers, pipe flood, writer queue pressure | Bounded queues everywhere, per-client rate limits and message caps, separate read connections, timeouts | A SYSTEM or administrator attacker can stop the service |

## 8. Acceptance criteria for the milestone

AC-1 Creating an alert writes the alert, its audit record and its outbox rows in one transaction; fault injection at every step leaves none or all of them.
AC-2 No state change exists without an audit record carrying the matching seal; the integrity check proves it over a randomised crash run.
AC-3 Only transitions in the table succeed, only for permitted roles, with required reasons (exhaustive test over every state pair and role).
AC-4 Two concurrent transitions from the same version never both apply; a retried `request_id` returns the original result.
AC-5 The partial unique index prevents two live alerts for one identity under concurrent writers.
AC-6 Restart preserves alerts, history and pending deliveries; no historical alert is re-notified.
AC-7 A failing, slow or throwing sink never loses, rolls back or alters an alert, and does not affect other sinks.
AC-8 Under database outage and overflow tests, every drop is counted and surfaced; the recovery summary is recorded.
AC-9 Tamper fixtures: edited alert row, edited transition, deleted mid-chain audit row are detected; tail truncation and rollback are detected only when an anchor survives, and the documentation states exactly that.
AC-10 Migration 3 applies on a database holding M2 and M3 data, refuses a newer database, and an edited migration is refused.
AC-11 Every benchmark workload runs reproducibly with environment capture; no result is quoted without its environment record.
AC-12 No new production dependency; the detection library still references no network assembly.
AC-13 Windows-only tests (pipe identity, notifications) are present, skipped off Windows with an explicit reason, and reported as skipped.

## 9. Prioritised implementation plan

| Priority | Step | Needs approval for | Windows needed |
|---|---|---|---|
| P0 | Design review and decisions D-1 to D-9 | decisions below | no |
| P0 | State machine and authorisation policy in `Matter.Alerts` with exhaustive tests (pure code) | M5 state renames | no |
| P0 | Persisted contracts and validators in `Matter.Contracts` | new contract version | no |
| P0 | Additive `AuditStore` overload (append within a transaction) and migration 3 | change to M2 code | no |
| P0 | `AlertRepository` with atomic create, merge, transition; the shared contract test suite against an in-memory and a SQLite implementation | none | no |
| P1 | Engine seam: engine hands `AlertCandidate` to `AlertService`; detection checkpoint and replay | change to M5 code | no |
| P1 | Outbox, dispatcher, local subscription, fake-sink fault tests | none | no |
| P1 | Recovery, overflow spool, corruption handling, clock guards | none | no |
| P1 | Benchmark harness (no-dependency macro harness first) and the first measured baseline | BenchmarkDotNet decision (D-8) | reference Windows machine for real numbers |
| P2 | Anchors: second location writer and start-up comparison | anchor location decision (D-2) | yes for Event Log |
| P2 | IPC contract and in-process test host; named pipe transport | none | yes |
| P2 | Notification sink in the UI session | UI process decision | yes |
| P3 | TPM-backed rollback counter; remote sink (separate ADR, dependency and network review); archive and reseed of audit segments | each separate decision | yes |

Windows-only code cannot be run locally, so every item marked yes is verified only on the Windows CI runner and is reported as untested until it runs there.

## 10. Unresolved decisions requiring approval

| Id | Decision | Recommendation |
|---|---|---|
| D-1 | Modify M2 `AuditStore` with an additive transaction-scoped overload, or create a separate alert chain | Additive overload; a second chain doubles the integrity story |
| D-2 | Anchor location for Phase 1 (Windows Event Log, a separate file with a different ACL, or both) and whether to design for a TPM counter | Both Event Log and a separate file; TPM later |
| D-3 | Persisted `AlertRecord` in `Matter.Contracts` (new contract) versus persisting the M5 type | Contracts |
| D-4 | Recurrence rules (section 3.2), in particular that a recurrence after Resolved or Dismissed outside the window creates a linked new alert | Accept as written |
| D-5 | Audit growth: archive and reseed policy, since audit rows are never deleted | Separate ADR before the first release |
| D-6 | Audit verification schedule: full at start, incremental later | Accept; measure cost first |
| D-7 | Integrity incident handling: refuse human transitions until an administrator starts a new audit segment | Accept; needs segment support in M2 |
| D-8 | Allow BenchmarkDotNet (a development-only package) after a dependency review, or limit M6 to a custom harness | Custom macro harness now, BenchmarkDotNet for micro-benchmarks only after review |
| D-9 | One shared write connection with telemetry, or separate connections | Separate; decide with benchmark W9 |
| D-10 | Whether the M6 branch also includes the engine seam (M5 change) | Yes, as one reviewable commit |
| D-11 | Remove M5's auto-expiry of live alerts | Remove |
| D-12 | Roles: who counts as Operator and Administrator on a consumer machine | Operator is the interactive owner, Administrator is an elevated admin on the admin pipe |
