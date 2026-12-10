# Alert operations validation plan (proposed)

Status: proposed. No test described here exists yet. This plan defines what must be shown before any M6 feature is marked complete, following the repository rule that no feature is complete without tests.

## 1. Strategy

Layers, all runnable offline: pure domain tests (no I/O), repository contract tests run against two implementations (in-memory and SQLite) so they cannot diverge, fault-injection tests, crash tests with a child process, tamper tests on real database files, concurrency tests, fuzz and boundary tests, and Windows-only tests that skip with an explicit reason elsewhere and are reported as skipped. Time is always a fake `TimeProvider`. Synthetic telemetry (the M5 builder) is the only telemetry used; no real malware.

## 2. Test matrix

| Area | Tests | Oracle |
|---|---|---|
| State machine | Exhaustive 8 by 8 state pairs, 4 roles, 3 severity bands, with and without required reason, note and duration; random operation sequences checking invariants I-1 to I-8 | Independent table written in the test project from the specification, not imported from production |
| Authorisation | System cannot create via a transition; Observer cannot transition; Operator cannot do Administrator rows; Administrator cannot skip the table; denied attempts audited | Permission matrix in ALERT_STATE_MACHINE.md |
| Repository contract | Create, merge, recurrence rules, event-ref idempotence, cursor listing, filters, version conflicts, request replay, history bounds | Same suite run on both implementations |
| Atomicity | Fail after the alert update but before the audit append, after audit but before the outbox, at commit; verify no partial state. Failure injection by a SQLite trigger that raises on a chosen table and by a throwing audit writer | Invariant checker: every alert version has exactly one audit record with the same seal; every outbox row has an alert version |
| Concurrency | 32 threads transition one alert; 32 threads create the same identity; creates racing merges; a writer racing the retention purge; no deadlock, no lost update, one live alert per identity | Invariant checker plus counts |
| Idempotency and replay | Repeat `request_id`; replay after restart; replay with stale `expected_version` | Stored outcome equals original |
| Crash consistency | A child process runs a randomised workload and is killed (hard kill) at random points, 1,000 iterations per run; the parent reopens and checks invariants, audit chain verification, `integrity_check`, no `InFlight` rows after recovery | Invariant checker |
| Recovery | Restart with pending outbox rows, expired suppressions, a detection checkpoint behind the store; verify replay does not duplicate alerts or notify twice | Counts |
| Tamper | Edit alert severity; edit state; delete a transition; edit an audit row; delete a mid-chain audit row; truncate the audit tail with no anchor (expected not detected, documented); the same with an anchor (expected detected); restore an older copy of the database with and without an anchor; drop triggers and rebuild chain (expected not detected; test asserts the documented limitation) | Documented detection table (design document 3.9) |
| Storage faults | Simulated `SQLITE_FULL` by `PRAGMA max_page_count`; open failure; locked database; corrupt header and corrupt page fixtures; read-only file | Health state and counters; no deleted file; the corrupt file is renamed |
| Overflow | Database outage plus flood: queue and spool capacities honoured; drops counted and priority respected; recovery summary written | Counters equal injected minus stored |
| Clock | Backward and forward jumps around suppression expiry, retention, dedup windows, and anchors | Behaviour in design document section 5 |
| Migration | Apply 3 on an M2 plus M3 database with data; refuse a newer database; refuse an edited migration; schema checks (CHECK constraints reject bad state; partial unique index works) | Golden schema snapshot |
| Retention | Closed alerts removed oldest first at caps; live alerts never removed; purge audited; transitions go with their alert | Counts |
| Untrusted input | Fuzz IPC messages (random bytes, oversize, nesting, invalid UTF-8, unknown enum values, newer schema versions); stored-JSON poisoning; control and bidirectional characters in rule titles and notes | No exception escapes unclassified; bounded time and memory |
| Delivery | Fake sinks (fast, slow, failing, throwing, hanging, huge output, ignoring cancellation, re-entrant attempts); circuit breaker; backoff schedule with a fake clock; per-class projection checks | Outbox state and alert unchanged |
| Subscriptions | Slow subscriber; many subscribers; resync by cursor | Writer latency unaffected (threshold from the benchmark baseline) |
| Safety (structural) | Reflection test: no public member named like a response action; `Matter.Alerts` and `Matter.Storage` reference no network assembly; no sink interface method returns a state mutation; the IPC contract has no create or set-state command | As in M5 safety tests |
| Windows only | Pipe DACL, `FirstPipeInstance`, identity from connection, remote client refusal, toast text, Event Log anchor | Run on the Windows CI runner; reported as skipped elsewhere, never as passed |
| Regression | Each defect found during M6 gets a named case | |
| Mutation checks | Remove one transition row, one role check, the version check, the seal check, the audit append in the transaction, the unique index; each must make at least one test fail | Recorded in the PR |

## 3. Experimental-rule alert policy

Alerts from the three experimental rules carry the experimental label in persistence, projection, notification and IPC output. Tests assert it survives every hop. Tests assert that no sink or command changes a rule's maturity and that `IncludesSynthetic` is visible.

## 4. Traceability

Each acceptance criterion in the design (AC-1 to AC-13) and delivery document (DA-1 to DA-8) maps to named tests; the PR description must list the mapping and the measured totals, with Windows-only tests shown as skipped.

| Criterion | Primary tests |
|---|---|
| AC-1, AC-2 | Atomicity, Crash consistency |
| AC-3 | State machine, Authorisation |
| AC-4, AC-5 | Concurrency, Idempotency |
| AC-6 | Recovery |
| AC-7, DA-1 to DA-5 | Delivery, Subscriptions |
| AC-8 | Overflow, Storage faults |
| AC-9 | Tamper |
| AC-10 | Migration |
| AC-11 | Benchmark reproducibility test (the harness re-run produces the same workload hash) |
| AC-12, DA-7 | Safety (structural) |
| AC-13, DA-8 | Windows only |

## 5. Exit rule

M6 is not described as complete until: all criteria pass on Linux CI and the Windows runner; skipped tests are listed with reasons; mutation checks recorded; the tamper table in the documentation matches test outcomes; the benchmark baseline exists with its environment record or the PR states that none exists; the limitations section is updated. No document claims the alert subsystem protects a user; alerts are the output of experimental rules.
