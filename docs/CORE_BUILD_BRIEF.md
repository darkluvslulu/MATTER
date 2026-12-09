# Core Build Brief: Phase 1 (Service Skeleton and Storage)

Purpose: the starting file for building the MATTER core. It defines the work packages, order, constraints and exit criteria for Phase 1 of the [roadmap](ROADMAP.md). Read first: [ARCHITECTURE](ARCHITECTURE.md), [SECURITY_BOUNDARIES](SECURITY_BOUNDARIES.md), [THREAT_MODEL](THREAT_MODEL.md), ADRs 0001, 0003, 0015, 0016, 0019.

## Starting state

Exists, built and unit-tested: `Matter.Contracts` (SecurityEvent, AuditRecord, HealthReport and validators), `Matter.Core` (BoundedEventBuffer, Result) and `Matter.Diagnostics` (HealthAggregator). Nothing else. Nothing in Phase 1 may be described as protection.

## Rules for every work package

1. One branch and one pull request per package (`feature/<id>-name`); small diffs; `main` stays green.
2. Write or update the ADR before code when a decision is open.
3. Tests first or alongside: positive, negative, failure and hostile-input cases. Update `docs/features/features.psv` only with evidence, then run `python3 tools/feature_catalogue.py generate`.
4. Add any privileged operation to the register in SECURITY_BOUNDARIES.md in the same pull request.
5. No new dependency without the DEPENDENCY_POLICY review. No project is created without code and tests.
6. Windows-only code targets `net10.0-windows`; Contracts and Core stay platform-neutral.

## Work packages (in order)

| # | Package | Deliverable | Features | Exit evidence |
|---|---|---|---|---|
| WP1 | Result, health and audit primitives (done on branch `feature/m1-core-primitives`, pending review) | `Matter.Core` `Result`/`OperationError`; time via `TimeProvider` (no custom clock, ADR-0020); health and audit contracts; `Matter.Diagnostics` aggregator | EDR-011 (partial) | 91 unit tests |
| WP2 | Event pipeline | `Matter.Core` or `Matter.Service` library: staged pipeline with bounded stages, priority shedding (alerts survive informational flood), loss counters, health snapshot | EDR-002, EDR-011, PRF-001 | Flood test: memory bounded, drops counted, alerts retained |
| WP3 | Storage (partly done on branch `feature/m2-storage-foundation`: migrations, integrity, audit chain; retention, event tables, corruption-to-health wiring, file ACLs remaining) | New `Matter.Storage`: SQLite (Microsoft.Data.Sqlite 10.0.x), WAL, migrations, parameterised access only, hash-chained event/audit tables, verification routine, corruption handling | EDR-003, PRF-010 | Tamper test breaks chain; corrupt-file test yields health event and recovery |
| WP4 | Policy | New `Matter.Policy`: schema-validated, versioned policy; default-deny; last-good fallback; monotonic version; signature verification interface (Ed25519) | SYS-015 | Unknown key, downgrade, unsigned, corrupt tests |
| WP5 | IPC contract | `Matter.Contracts`: framed messages, command registry with required principal, size limits, nonce/counter | SYS-014 | Malformed, oversize, replay, unknown-command tests |
| WP6 | Service host | New `Matter.Service` (net10.0-windows): Windows service host, startup integrity check, named-pipe server with explicit DACL, authorisation by caller identity, health reporting, SCM recovery configuration | SYS-014, SYS-003, SYS-008 | Integration tests on Windows runner; unauthorised client rejected |
| WP7 | Process sensor spike | Time-boxed spike: ETW process start/stop via TraceEvent in the service; measure loss, latency, memory; write findings into ADR-0003 | BEH-001, BEH-002 | Report with numbers on a recorded machine |
| WP8 | Test projects | Create Integration, Security, Faults and Benchmarks projects when each has its first real test | testing strategy | CI runs them |
| WP9 | Reference machine | Define and record hardware and workloads; baseline idle memory and CPU | PRF-002 | Documented baseline |

## Design constraints to honour

- Validation before queueing: every event passes `SecurityEventValidator`; invalid events are counted and surfaced, never dropped silently.
- Locally originated events default to `EventTrust.Unverified`; only the service raises trust.
- Errors never become Clean, healthy or green. Every component exposes a health state.
- Service authorises each command; the UI is never an authority.
- Hash chain: each row stores a hash over its content plus the previous row hash; verification reports the first broken row.
- Time ordering uses sequence numbers, not wall-clock alone.

## Definition of done for Phase 1

All packages merged; CI green on Windows; integration, security and fault tests pass; fault matrix (crash, disk full, corrupt DB, ETW loss, invalid policy, unauthorised IPC) demonstrated; idle budget measured against PERFORMANCE_REQUIREMENTS; catalogue statuses updated honestly; Phase 2 plan reviewed. Result: a service that records and protects its own telemetry and refuses unauthorised commands. It still does not scan or block anything.

## First actions

1. Create the GitHub branch protection rule for `main` (require CI, require review).
2. Start WP1 and WP2 (platform-neutral, can be developed and tested anywhere).
3. Decide the service account model (open question in ARCHITECTURE section 5) before WP6.
