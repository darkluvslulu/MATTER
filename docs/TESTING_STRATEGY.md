# Testing Strategy

## 1. Principles

No feature is Tested without automated tests that pass in CI, and not Verified without lab evidence. Every security engine needs positive and negative cases, false-positive and false-negative checks, and failure-mode tests. Untrusted input handlers are fuzzed.

## 2. Test projects

Projects are created when their first real test exists, to avoid empty scaffolding.

| Discipline | Project | State |
|---|---|---|
| Unit | Matter.Contracts.Tests, Matter.Core.Tests, Matter.Diagnostics.Tests, Matter.Storage.Tests, Matter.Telemetry.Tests, Matter.ProcessIntelligence.Tests, Matter.Detection.Tests (one per library) | Exist; 435 tests pass on Linux (446 total), 11 Windows-only tests skipped |
| Windows integration | Matter.Telemetry.Windows.Tests (Toolhelp, event log probe and reader against a custom log), Matter.ProcessIntelligence.Windows.Tests (process handle inspection, identity mismatch, access denial, embedded signatures, a real parent and child chain) | Exist; skipped with an explicit reason off Windows; not yet executed (runs on the Windows CI runner) |
| Integration | Matter.Tests.Integration (service + storage + IPC on a test host) | Planned, Phase 1 |
| Security | Matter.Tests.Security (authorisation, malformed input, tamper) | Planned, Phase 1 |
| Performance | Matter.Benchmarks (BenchmarkDotNet) | Planned, Phase 1 |
| Compatibility | Matter.Tests.Compatibility (Windows builds, Defender coexistence, locales) | Planned, Phase 2 |
| Regression | Matter.Tests.Regression (fixed corpora, past defects) | Planned, Phase 2 |
| Fault injection | Matter.Tests.Faults (crash, disk full, corrupt DB, ETW loss, interrupted update) | Planned, Phase 1 |
| Adversarial simulation | Lab harness, VM-only, outside normal CI | Planned, Phase 3 |

Framework: xunit.v3 on Microsoft.Testing.Platform (ADR-0019). Windows-only tests are tagged and run on Windows runners.

## 3. Required cases per engine

Positive (detects the harmless artefact), negative (clean corpus stays clean), boundary (limits, timeouts, empty, huge), hostile (malformed, nested, oversized), failure (dependency throws, storage unavailable), recovery (state after restart), and determinism (same input, same verdict).

## 4. Safe handling of samples

- Pipeline validation uses EICAR and purpose-built harmless simulators written in this repository (for example a process that creates and renames dummy files to exercise ransomware heuristics, and benign scripts mimicking command-line patterns).
- Real malware is never stored in the repository and never executed on a developer's primary machine. Adversarial runs happen in isolated virtual machines with snapshots, host-only or no networking, no shared folders or clipboard, and revert after each run.
- Samples are referenced by hash and kept outside the repository in access-controlled storage.
- Note: the EICAR file is detected by most antivirus products, including Defender. Do not store it in the repository as a file; tests generate it at run time (string split in source) into a temporary directory, and lab VMs exclude the test directory deliberately.

## 5. Corpora and effectiveness measurement

Maintain a clean corpus (system binaries, common software) for false-positive checks and a harmless-simulation set for detection checks. Any published rate must follow ADR-0014 and TI-012: corpus description, version, date, method, and limitations.

## 6. CI gates

Restore in locked mode, format check, warnings as errors, build, tests, vulnerable-package audit (including transitive), CodeQL, feature-catalogue consistency. Planned additions: fuzz smoke tests, benchmark regression check on a self-hosted reference runner, licence audit.

## 7. Security regression conventions

Every defect or security-relevant rule gets a named test that would have caught it (for example `MalformedKind_IsRejected` includes the trailing-newline case). Security-critical components additionally need: a fail-closed test (error never yields a permissive result), a hostile-input test with explicit limits, and a bounded-resource test. Test names state the behaviour. Tests must not use arbitrary sleeps; use cancellation, completion sources, or a fake `TimeProvider`.

## 8. Verification status of the foundation

Unit tests currently cover: migrations (rollback, newer database, edited migration, gaps), SQLite integrity, hash-chained audit log tamper detection, result type (default is failure), health validation and fail-closed aggregation (throw, timeout, null, malformed, mislabelled, empty set, cancellation), audit record validation, event validator (valid, null, schema, id, timezone, sequence, unknown enums, malformed/overlong kinds, control characters, attribute limits, multi-error reporting) and the bounded buffer (capacity, FIFO, drop accounting, concurrent producers). One defect was found and fixed by these tests: a trailing newline passed the regular-expression anchor `$`; patterns now use `\z`.

## 9. Telemetry foundation tests (Milestone 3)

Deterministic: a manual `TimeProvider`, a recording sink that can fail or throw, and synthetic events built in the test project only. Covered: event ordering and late events, duplicates (including across a restart), missing events and reordering inside the grace period, queue exhaustion and priority retention, tail drops, malformed and synthetic events, a 200,000 event stream with exact accounting (received equals released plus dropped plus rejected plus duplicates; the gaps reported equal the drops), sink failure and recovery with a SinkFailure gap, a throwing sink, collector restart with backoff, epochs and gaps, unavailable sources, isolation between collectors, cancellation, bounded memory of the duplicate cache and gap tracker, concurrent producers, event log XML parsing and mapping (DTD, size, field limits, minimisation, look-alike providers), process snapshot diff (baseline, PID reuse, parent rules, caps), JSON polymorphism, and in storage: atomic rollback, row cap, tampered rows, checkpoints, restart persistence and an end-to-end outage through the real store.

Not yet covered: executing the Windows tests, a process-level memory measurement under flood (the tests assert queue bounds and counters, not resident memory), disk-full on a real file system, and any ETW, file, registry or network source.

## 10. Process intelligence tests (Milestone 4)

Deterministic: manual time, synthetic events, fake inspectors, a real temporary-file hasher. Covered: PID reuse in both directions, a parent that exited before the child existed, inferred exits, an older process arriving late, duplicates, exit before start, child before parent, parent cycles, depth limits, every bound (running, exited by count and by age, children, waiting, pending exits, image conflicts, hash cache, enrichment queue), a 200,000-event churn with heavy id reuse and exact counters, concurrent application, enrichment states for exited, inaccessible and reused-id processes, no file read under pressure, command-line policy (text never present), validation of every produced payload, hostile payloads (bad hash, SID, thumbprint, state mismatch), sink ordering after storage failure and retry, queue refusal accounting, worker restart with queued work, and an end-to-end snapshot to engine to enrichment to relationship tags run. Windows-only tests (skipped off Windows, not yet executed) cover the inspector against a real process, a forged start time, an exited process, access denial across many processes, signature reading, and a real child process linked to the test process.

Not covered: execution of the Windows tests, behaviour with an unprivileged account, memory consumption measured at process level, restart replay of the table from storage (not built), and any measurement of detection quality (nothing here detects).
