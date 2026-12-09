# Architecture

Status: design. Only `Matter.Contracts` and `Matter.Core` exist in code today.

## 1. Process model

```
 Standard user context                          SYSTEM / virtual service account
 +------------------+   +----------------+     +--------------------------------------------+
 | Matter.Desktop   |   | Matter.Agent   |     | Matter.Service                             |
 | Avalonia UI      |   | per-user tasks |     |  sensors -> pipeline -> detection/policy   |
 | (client only)    |   | notifications  |     |  storage, response, update verification    |
 +--------+---------+   +-------+--------+     +----------+---------------------+-----------+
          |  authenticated named pipe (ADR-0015)         |                     |
          +----------------------+-----------------------+                     |
                                                                 spawns restricted workers
                                                                 +-----------------------------+
                                                                 | Matter.ScanWorker (planned)  |
                                                                 | YARA-X, archive, PE parsing  |
                                                                 | job object, low integrity    |
                                                                 +-----------------------------+
```

A. User interface: Matter.Desktop. Unprivileged, replaceable, holds no secrets, makes no security decision.
B. Unprivileged sensor: Matter.Agent. Collects only data requiring user context (session state, notification display, user-profile reads). Its output is untrusted by the service.
C. Privileged service: Matter.Service. Owns ETW sessions, WFP filters, the event store, quarantine, remediation, signature verification of updates, and IPC authorisation.
D. Detection and policy engines: libraries hosted by the service; risky parsers hosted by restricted workers.
E. Protected local storage: SQLite database and quarantine vault in a service-owned ACL-protected directory.

Protection continues without the UI; the UI reconnects and displays state. The service restarts on failure through SCM recovery actions, and the watchdog reports repeated crashes (SYS-003, SYS-008).

## 2. Components

| Project | State | Responsibility | Boundary rule |
|---|---|---|---|
| Matter.Contracts | Implemented, unit-tested | Event, audit and health schemas with validators; IPC message types (later) | No dependencies; no logic beyond validation |
| Matter.Core | Implemented, unit-tested | Bounded buffer, `Result`/`OperationError`; time via `System.TimeProvider` | No Windows APIs; no dependencies (ADR-0020) |
| Matter.Service | Planned (Phase 1) | Host, sensors, pipeline, IPC server | Only process with privileged APIs |
| Matter.Detection | Planned (Phase 2) | Stage pipeline, rule engine, scoring | Pure logic over contracts; no IO of its own |
| Matter.FileIntelligence | Planned (Phase 2) | Hashing, PE/type analysis, Authenticode | Parsing happens in workers |
| Matter.NetworkIntelligence | Planned (Phase 3) | Connection/DNS analysis | Reads from pipeline, writes verdicts |
| Matter.ThreatIntelligence | Planned (Phase 2) | Signed bundle load, indicator model | Verify before parse |
| Matter.Policy | Planned (Phase 1) | Signed policy evaluation, authorisation decisions | Default deny |
| Matter.Storage | Implemented (migrations, integrity check, audit hash chain), unit-tested; telemetry events (row-capped) and collector checkpoints (migration 2); audit retention planned | SQLite access, migrations, tamper-evident audit log | Parameterised queries only; only project referencing SQLite (ADR-0021); references Matter.Telemetry for `ITelemetrySink` |
| Matter.Response | Planned (Phase 3) | Plans, actions, undo, audit | Every action preceded by audit record |
| Matter.Diagnostics | Implemented (health aggregation), unit-tested; bundles planned | Fail-closed health aggregation; redacted bundles later | Depends on Contracts only (ADR-0020) |
| Matter.Desktop / Agent | Planned (Phase 4) | UI, user-context tasks | Pure IPC clients |
| Matter.Telemetry | Implemented, unit-tested (Milestone 3) | Collector framework, bounded priority ingest, validation, deduplication, ordering, gap accounting, supervisor, health, process snapshot and event log mapping | Platform-neutral, no third-party dependencies; no detection logic (ADR-0023) |
| Matter.Telemetry.Windows | Implemented, compiled; Windows tests run only on Windows CI (Milestone 3) | Toolhelp process enumerator and Windows Event Log reader | Only project referencing `System.Diagnostics.EventLog`; never elevates (ADR-0024) |
| Matter.ProcessIntelligence | Implemented, unit-tested (Milestone 4) | Process identity, bounded relationship table, asynchronous enrichment, descriptive relationship context | Platform-neutral, no third-party dependencies; records facts only, no verdicts and no response (ADR-0025, ADR-0026) |
| Matter.ProcessIntelligence.Windows | Implemented, compiled; Windows tests run only on Windows CI (Milestone 4) | Identity-checked process handle inspection, token context, embedded signature reader | Never requests debug privilege or reads process memory; signature result is unverified (ADR-0026) |
| Matter.Detection | Implemented, unit-tested, experimental (Milestone 5) | Versioned deterministic rules, typed inputs, bounded correlation state, explainable scoring, alert deduplication and lifecycle, validation framework | Platform-neutral; no network, no response, no model; shipped rules are experimental and validated on synthetic telemetry only (ADR-0027, ADR-0028) |
| Matter.Protection (provisional) | Merged | Lives in Service until a boundary is proven | See ADR-0001 |

Projects are created only with code and tests. Dependencies point inward: UI and Agent depend on Contracts; Service depends on engines; engines depend on Contracts and Core; Diagnostics depends on Contracts; Contracts and Core depend on nothing.

## 3. Windows interfaces evaluated

| Interface | Use | Verdict |
|---|---|---|
| ETW (TraceEvent) | Process, file, registry, network, DNS, script telemetry | Primary sensor; lossy; observation only (ADR-0003) |
| Windows Event Log subscription | Logon and audit events | Use for identity events |
| ReadDirectoryChangesW / USN journal | Volume-level file change feed | Complement or fallback to ETW file events |
| WFP user-mode API | Block and isolate network traffic | Adopt without callout driver (ADR-0004) |
| Windows Firewall COM | Rule audit | Read-only |
| WinVerifyTrust | Authenticode | Adopt (ADR-0008) |
| AMSI | Script content | Open question; needs native shim (ADR-0009) |
| Minifilter / kernel callbacks | Pre-execution blocking, self-protection | Deferred (ADR-0005) |
| ETW Threat-Intelligence provider | Injection telemetry | Not available without protected antimalware process; excluded |
| Windows Security Center registration | Active-AV status | Requires MVI; not pursued (ADR-0010) |
| Job objects, restricted tokens, AppContainer | Worker isolation | Adopt for scan workers |
| DPAPI | Local secret protection | Adopt with documented limits |

## 4. Architectural risks

| Risk | Impact | Mitigation |
|---|---|---|
| ETW event loss under load | Blind spots | Count loss, report degraded state, size buffers, benchmark |
| Admin-level attacker stops or blinds user-mode protection | Total bypass | Detect and report; no claims of prevention; document limits |
| Native parser vulnerabilities (YARA-X, archive, PE) | Service compromise | Isolated low-privilege workers, fuzzing, timeouts |
| Same-user malware abuses UI pipe | Unauthorised actions | Service-side authorisation, elevated channel for sensitive actions |
| Update or rule compromise | Mass impact | Separate signing keys, monotonic versions, rollback prevention |
| Dependency supply chain | Compromised build | Locked restore, audit, minimal packages, review |
| False positives causing destructive remediation | User harm | Plan-approve-audit-undo; default confirm for destructive classes |
| Feature creep | Unfinished security claims | Status discipline; catalogue is a plan |
| No Defender-level prevention (no driver) | Weaker than commercial AV | Honest positioning; complementary role |

## 5. Unresolved decisions

1. AMSI shim: is a small native component acceptable alongside a C# core (ADR-0009)?
2. YARA-X binding: in-repo P/Invoke versus third-party wrapper (ADR-0007).
3. Code-signing certificate source for an open-source project (ADR-0006).
4. ETW provider coverage and event fields on the target Windows 11 build: needs a spike before sensor features move past Researching.
5. Service identity: LocalSystem versus virtual service account with specific privileges.
6. Database encryption and key management (ADR-0016, SYS-010).
7. Whether Native AOT/trimming is viable for the service and workers.
8. Reference hardware for performance budgets.
9. Whether and when to pursue a driver or MVI (reopens ADR-0005 and ADR-0010).
