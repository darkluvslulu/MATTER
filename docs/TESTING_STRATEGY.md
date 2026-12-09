# Testing Strategy

## 1. Principles

No feature is Tested without automated tests that pass in CI, and not Verified without lab evidence. Every security engine needs positive and negative cases, false-positive and false-negative checks, and failure-mode tests. Untrusted input handlers are fuzzed.

## 2. Test projects

Projects are created when their first real test exists, to avoid empty scaffolding.

| Discipline | Project | State |
|---|---|---|
| Unit | Matter.Contracts.Tests, Matter.Core.Tests, Matter.Diagnostics.Tests, Matter.Storage.Tests (one per library) | Exist; 109 tests pass |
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
