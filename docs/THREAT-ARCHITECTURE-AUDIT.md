# Threat architecture and readiness audit

Status: proposed, awaiting review. Date: 2026-12-09. Auditor role: principal security architect and endpoint security engineer.

This audit makes no code, detection or documentation changes. It does not commit, push, merge or alter settings. Where it finds an error in documents on PR #6, including its own earlier text, it lists the correction as a proposal.

Companion files: [architecture dependency graph](audit/architecture-dependency-graph.svg) (script: [architecture-dependency-graph.py](audit/architecture-dependency-graph.py)) and [proposed ADRs](audit/PROPOSED-ADRS.md).

## 1. Executive summary

- The implemented code is a foundation, not a security platform. On the Milestone 2 branch there are 1,159 lines of source in four libraries (contracts, core primitives, health aggregation, SQLite audit store). There is no service host, IPC, sensor, event store, detection engine, response mechanism, agent or UI.
- None of the 23 threat requirements is met. Thirteen have only generic primitives to build on, six have nothing, four have an accepted design but no code. Evidence is in section 4.
- None of the 17 planned detections can be implemented today. Every one needs a service host, an ingest pipeline and a sensor, and none of the telemetry assumptions has been verified on a Windows 11 build (ADR-0003 requires a spike first). Four detections rely on telemetry that is unsupported, excluded by an accepted ADR, or unverified: DET-001 (entropy), DET-003, DET-007 (handle access) and DET-013 (token abuse) (section 5).
- The PR #6 documents contain errors that this audit found by checking them against the repository and the ATT&CK data: a false statement about ATT&CK technique T1562, a contradiction of ADR-0003 on the ETW Threat-Intelligence provider, a misattribution of ADR-0004, an unsupported entropy telemetry assumption, and invalid technique IDs extracted from sources. Section 3 lists them.
- The current code has two defects relevant to the threat directive: the event buffer drops the newest event regardless of severity (flood-based blinding), and the storage API exposes a raw database connection that bypasses the append-only audit store.
- Recommended next milestone: Milestone 3, service host and loss-accounted ingest spine (section 8). It contains no sensors, detections, IPC or response, and it depends on PRs #4 and #5 being merged by the owner.

## 2. Evidence base and method

| Item | Evidence |
|---|---|
| Repository state | `main`; branches `feature/m1-core-primitives` (PR #4), `feature/m2-storage-foundation` (PR #5, stacked), `docs/threat-informed-research` (PR #6). All open, none merged. CI conclusions on all three PRs are SUCCESS |
| Code inspected | Every source file on the M2 branch (contracts, buffer, health aggregator, `AuditStore`, `MatterDatabase`, `Schema`, migrations) |
| Tests | `dotnet test` on the M2 branch in this audit: 109 passed, 0 failed, 0 skipped. Test pass shows the foundation behaves as tested, not that any security requirement is met |
| Documents read | ADR-0001 to ADR-0022 (heads), SECURITY_BOUNDARIES, DATA_FLOW, THREAT_MODEL, TESTING_STRATEGY, PERFORMANCE_REQUIREMENTS, ROADMAP, FEATURE_CATALOGUE, and the five PR #6 documents |
| ATT&CK check | Every technique ID in the docs of all branches (145 distinct IDs) checked against the pinned ATT&CK Enterprise v20.1 STIX data (collection modified 2026-11-05) from [mitre-attack/attack-stix-data](https://github.com/mitre-attack/attack-stix-data), including `revoked-by` relationships |
| Not done | No Windows runtime test of any sensor; no ETW provider field verification; no performance measurement; no review of GitHub settings |

Readiness scale used in this audit:

- R0: no foundation.
- R1: only generic primitives (contracts, buffer, audit chain, health) exist.
- R2: an accepted ADR or boundary document describes the design, but no code exists.
- R3 (spike-verified) and above: not reached by anything.

## 3. Findings in the documentation set

### 3.1 Errors and contradictions

| ID | Finding | Evidence | Proposed correction (not applied) |
|---|---|---|---|
| D-01 | THREAT-MODEL.md section 1 says "T1562 still exists in v20.1 for several sub-techniques". That is false: T1562 and T1562.001 are revoked and replaced by T1685. It also reads as if T1562.001 were still current | STIX data: T1562 revoked-by T1685; T1562.001 revoked-by T1685 | Replace the sentence with the table in section 7 |
| D-02 | THREAT-MODEL.md TIR-06 and section 7 item 3 treat ETW Threat-Intelligence access as an open question "to be researched" | ADR-0003 already excludes that provider; the catalogue says "Threat-Intelligence ETW needs PPL; not assumed" | State that LSASS handle access has no accepted source and propose an alternative through an ADR (P01) |
| D-03 | THREAT-MODEL.md TIR-03 says ETW network visibility is limited "because ADR-0004 keeps WFP user-mode only", and DETECTION-COVERAGE says the network source is undecided | ADR-0004 concerns enforcement, not telemetry. ADR-0003 already selects Kernel-Network and TCPIP. The real unknown is field coverage | Cite ADR-0003 and mark field coverage as unverified |
| D-04 | DET-001 lists "entropy sample" as telemetry. ETW file events carry no file content. No source exists | ADR-0003 providers; no content provider | Mark entropy as unsupported until a worker-based sampling design exists (P03) |
| D-05 | SECURITY-VALIDATION.md says the performance budget is "not defined". Budgets exist (P-1 and others) with an undefined reference machine, and TESTING_STRATEGY already plans fault injection, an adversarial lab, corpora and a CI gate structure | PERFORMANCE_REQUIREMENTS, ADR-0012, TESTING_STRATEGY section 2 | Reference those documents; remove the duplicate lab description or reconcile it |
| D-06 | THREAT-MODEL.md sections 5 and 6 repeat trust zones, the privileged-operation register and the plan-before-action rule that SECURITY_BOUNDARIES and DATA_FLOW already define | SECURITY_BOUNDARIES sections 1 to 3; DATA_FLOW section 3 | Link to the existing documents; keep only new requirements |
| D-07 | Section 6 rule 6 (evidence first) conflicts with the speed that ransomware response needs, and with SECURITY_BOUNDARIES (persisted plan and audit entry before execution) in ordering | The two orderings are not reconciled | Order: audit entry, then non-destructive suspend, then bounded evidence capture, then any destructive step (P07) |
| D-08 | THREAT-MODEL.md labels telemetry flooding as T17. In THREAT_MODEL.md T17 is decompression bomb and resource exhaustion in scanning. The register has no entries for replay, downgrade, audit truncation or telemetry flooding | THREAT_MODEL.md T1 to T21 | Add new register entries in a separate change (P12) |
| D-09 | DETECTION-COVERAGE rows for INC-018 and INC-019 say "DET-001 (if ransomware)". The cause is not established in the sources | THREAT-RESEARCH evidence files | Change to "not assessed" |
| D-10 | TIR-10 maps EDR-004 (incident timeline view) as an existing feature. A timeline view is not an exfiltration detection. TIR-16, TIR-20 mappings (EDR-009, TI-009) are loose | Catalogue names | Say "no catalogue feature" for TIR-10; keep loose mappings labelled as related |
| D-11 | Two threat model files with near-identical names, and no checker ties TIR, DET and catalogue IDs together; `tools/feature_catalogue.py check` verifies only the catalogue | Repository | Naming decision (P13); optional traceability check |
| D-12 | Statements in THREAT-MODEL.md about ETW event IDs and Defender behaviour are from memory and not verified | Not sourced | Mark as "to verify" in the sensor capability ADR |

### 3.2 ATT&CK version discrepancy

The existing THREAT_MODEL.md and PR #6 files were written against older technique numbering. Against the pinned v20.1 data:

| ID in docs | Status in v20.1 | Current ID | Where used |
|---|---|---|---|
| T1562.001 | revoked | T1685 Disable or Modify Tools | THREAT_MODEL T9, T18; DET-012; PR #6 text |
| T1562 | revoked | T1685 | THREAT_MODEL T12 |
| T1562.004 | revoked | T1686 Disable or Modify System Firewall | INC-015 evidence |
| T1070.001 | revoked | T1685.005 Clear Windows Event Logs | INC-011, INC-014 evidence; PR #6 text |
| T1574.002 | revoked | T1574.001 Hijack Execution Flow: DLL | INC-011 evidence |
| T1101.001, T1101.003 | not found as techniques (T1101 itself is revoked) | probably T1110.001 Password Guessing and T1110.003 Password Spraying, which exist and are active; cause is an extraction error to be checked against the source | INC-003 evidence |
| T1070 | active | none | THREAT_MODEL T13 |

T1685 was created 14 April 2026 (v1.0, tactic Defense Impairment), so THREAT_MODEL.md, dated 2026-12-09, was stale on this point when written. Of 145 distinct IDs, 7 were flagged; the rest were found and active.

Recommended policy, not blind replacement (see P12):

1. Never overwrite a technique ID that a source cited. Record it as "as cited by source" with the source's date.
2. Add a second column "ATT&CK v20.1" for the current ID, and an `attack_version` field on every mapping.
3. A tool reads the pinned STIX file and reports revoked, deprecated and unknown IDs. It reports; people decide. It changes nothing.
4. Mappings stay an index; coverage claims depend on tests, not on a technique ID.

## 4. TIR implementation dependency matrix

Components C1 to C22 are those in the [dependency graph](audit/architecture-dependency-graph.svg). "Foundation present now" lists only code that exists on the M1/M2 branches.

| TIR | Topic | Components required | Foundation present now | Accepted design | Blockers and unknowns | Readiness |
|---|---|---|---|---|---|---|
| TIR-01 | Ransomware-like behaviour | C10 (file), C12, C13 (content sampling), C14, C8, C22 | Contracts, buffer, audit chain | RAN-001 to 004 are Proposed only; DATA_FLOW describes the path | ETW file events carry no content, so entropy (assumed in DET-001) has no source; needs post-write sampling by a worker (cost, race, file-read privilege). Baseline for backup, compression and installer false positives | R1 |
| TIR-02 | Recovery interference | C10 (process, command line), C11 (service/event log), C14 | Contracts | Catalogue only | Command-line route is observable if the provider supplies it (to verify); direct VSS API use and WMI-based deletion may not be visible | R1 |
| TIR-03 | SMB/worm propagation | C10 (network), C12 (rate windows), C14 (stateful) | Contracts, buffer | ADR-0003 names Kernel-Network and TCPIP | Per-process attribution of outbound and failed connection attempts is unverified; high event rate | R1 |
| TIR-04 | Exposure assessment | C11 (assessor), C8 | None | None | No component, no design, no patch-state or lifecycle data source, no offline update path for lifecycle data | R0 |
| TIR-05 | Remote service/process abuse | C10, C11 (SCM and Security log), C14 | Contracts | BEH-003 Proposed | Remote origin needs SMB server or Security audit events, which require audit policy that MATTER must not change silently; needs a guided-configuration decision | R1 |
| TIR-06 | Credential theft | C10, C11, C13, C14 | Contracts | ADR-0003 and catalogue exclude the ETW Threat-Intelligence provider | LSASS handle access has no accepted telemetry source; file-level copy of NTDS/SAM/SYSTEM can be observed through file events | R1 |
| TIR-07 | Living off the land | C10 (command line, parent), C14, C8 (baselines) | Contracts | ADR-0011 Sigma subset plus native rules | Chains and baselines exceed a stateless Sigma subset; false-positive budget undefined | R1 |
| TIR-08 | Persistence / privilege escalation | C10 (registry, image load, WMI), C11, C14 | Contracts | SYS-002, SYS-013 Proposed | Sideload logic needs signature enrichment (C13) and path baselines | R1 |
| TIR-09 | C2 / tunnelling | C10 (network, DNS), C14 | Contracts | ADR-0003 names DNS-Client | Beaconing needs time-series state and baselines; no design | R1 |
| TIR-10 | Staging / exfiltration | C10 (file and network bytes), C12, C14 | Contracts | No catalogue feature | Byte counts per process from ETW unverified; two-source correlation; the addendum maps EDR-004 (timeline view) here, which is not a detection | R1 |
| TIR-11 | Supply-chain integrity | C13 (signature, ADR-0008), C21, C14, C7 | None | ADR-0006 and ADR-0008 accepted (own updates) | Own-update design exists; vendor-process behavioural trust model undefined; key custody unresolved | R2 own updates, R1 vendor-process behaviour |
| TIR-12 | Web shell / server role | C10, C14 | Contracts | None | Scope decision outstanding: product targets Windows 11, server roles are not in scope | R1 (scope undecided) |
| TIR-13 | Defence evasion visibility | C10 (registry), C11 (Defender and Security logs), C14 | Contracts | ADR-0010 (observe, never modify Defender) | Registry changes protected by Tamper Protection may be blocked rather than logged; event IDs to verify | R1 |
| TIR-14 | Self-protection | C5, C6, C7, C9, C4 | Audit hash chain, fail-closed health aggregator | ADR-0015, SECURITY_BOUNDARIES; SYS-008, SYS-014, SYS-015 Proposed | Chain tamper-evident only (truncation undetected, stated in ADR-0021); no anti-replay design; no watchdog; service identity undecided | R1 |
| TIR-15 | Content and update safety | C21, C7, C5 | None | ADR-0006 (signed, monotonic, fallback); DATA_FLOW update path | No bundle format, no validation-before-activation implementation, no fault injection | R2 |
| TIR-16 | Outside-endpoint scope | Documentation; C18 for export | None | Scope notes | A scope statement, not a component; EDR-009 and TI-009 are the only related features | R0 |
| TIR-17 | Social-engineering follow-on | C14 (existing detections) | None | None | Same as TIR-16; follow-on host behaviour is covered only through other TIRs | R0 |
| TIR-18 | Evidence preservation | C16, C18, C8 | Audit chain only | EDR-009, EDR-012, RAN-010 Proposed | No evidence format, no capture ordering, no storage protection; conflicts with speed (see section 6) | R0 |
| TIR-19 | Containment and recovery | C16, C17, C7, C6, C8 | None | ADR-0004 (WFP user-mode, auto-release timer); SECURITY_BOUNDARIES plan-before-action | Isolation release timer lives in the service, so a crashed service can leave isolation in place; restore semantics undefined | R2 isolation concept, R0 recovery |
| TIR-20 | Multi-endpoint correlation | C15, C18 (export) | None | TI-009 Proposed | No export contract and no fleet component; product is local-first | R0 |
| TIR-21 | Flooding / exhaustion resilience | C2, C12 | BoundedEventBuffer (bounded, counts drops) | DATA_FLOW says shed lowest priority first | The buffer drops the newest item regardless of severity, so a flood of informational events can displace alerts; no per-class counters; no ingest pipeline | R1 with defect |
| TIR-22 | Rollback / downgrade protection | C21, C7 | None | ADR-0006 monotonic versions | The monotonic counter's storage and protection from an administrator-level rollback are undefined | R2 |
| TIR-23 | Vulnerability inventory | C11, C8 | None | SYS-004, SYS-005 Proposed | No vulnerability data source; offline operation requires a signed update path | R0 |


Summary: R0 six, R1 thirteen, R2 four, R3 none. No requirement is satisfied, and the matrix does not claim any is.

### 4.1 Dependency graph

![Architecture dependency graph](audit/architecture-dependency-graph.png)

Reading it: green boxes exist (on unmerged branches); yellow boxes have an accepted design but no code; red boxes have no accepted design. The critical path to any detection is C5 (service host), C8 (event store), C12 (ingest pipeline), C10 (sensors) and C14 (engine), in that dependency order, with C22 (validation) required before any detection is called working.

## 5. Readiness of the 17 planned detections

Telemetry candidates are limited to providers in ADR-0003 unless stated. "Verified" means demonstrated on a Windows 11 build; nothing is verified. Common prerequisites for all detections: C5, C8, C12, C10 or C11, C14, a fixture format and replay harness (C22), a benign-workload negative corpus, and a reference machine for performance (ADR-0012).

| DET | Telemetry source | Verified | Additional dependency | Assessment |
|---|---|---|---|---|
| DET-001 mass encryption | Kernel-File write, create, rename | No | Windowed per-process-tree counters; worker content sampling for entropy | Feasible without entropy; entropy unsupported as written (D-04) |
| DET-002 recovery interference | Kernel-Process (command line to verify); service control events | No | Lineage; event-log reader (C11) | Feasible by command line; API-level evasion is a blind spot |
| DET-003 raw disk write | Device open events are not an ADR-0003 source | No | Unknown | Unverified; possibly blocked |
| DET-004 SMB fan-out | Kernel-Network, TCPIP | No | Distinct-destination windows; per-process attribution of failed attempts to verify | Feasible if fields exist |
| DET-005 remote service install | Service control events (event log); Kernel-Process; Kernel-File | No | Remote origin needs SMB server or Security audit events, requires audit policy changes that MATTER must not make silently | Partial without origin |
| DET-006 ransom note, canary | Kernel-File create | No | Canary placement component (RAN-003) | Feasible |
| DET-007 LSASS, credential files | File events for NTDS, SAM, SYSTEM; handle access has no accepted source | No | Alternative handle-access source needs an ADR | File part feasible; handle part blocked |
| DET-008 LOLBin chains | Kernel-Process command line and parent | No | Native stateful rules; baseline | Feasible; false-positive risk high |
| DET-009 server worker spawns shell | Kernel-Process; Kernel-File | No | Server-role scope decision | Feasible technically; scope undecided |
| DET-010 archive and exfil staging | Kernel-File; Kernel-Network byte counts to verify | No | Two-source correlation | Partial |
| DET-011 trusted-process anomaly, sideload | Image-load events (to verify); Authenticode via worker | No | C13 enrichment; path baselines | Feasible with enrichment |
| DET-012 Defender disable before execution | Kernel-Registry; Defender operational log; PowerShell provider | No | Event-log reader (C11); read-only per ADR-0010 | Feasible; Tamper Protection may block rather than log |
| DET-013 WMI and token remote execution | WMI-Activity provider; no source named for token abuse | No | Unknown for tokens | WMI part feasible; token part unsupported |
| DET-014 log clearing, NTDS copy | Event log reader; file events | No | C11 | Feasible; late-stage |
| DET-015 credential-store access | Kernel-File read events | No | Read events are high volume; performance risk | Feasible with performance risk |
| DET-016 exposure audit | Registry and OS state queries | n/a | Assessor component (C11); lifecycle data source | No component or data source |
| DET-017 correlated baseline | Multiple | No | Baseline store (C8), engine support (BEH-011), false-positive budget | Weakest evidence; not feasible before the others |

Result: 0 of 17 are implementable now. Prerequisite count is the same for all; telemetry feasibility splits into: feasible if fields verified (DET-001 without entropy, 002, 004, 006, 008, 009, 011, 012, 014, 015), partial (005, 010, 013), blocked or unsupported (003, 007 handle part, 013 token part), and no component (016, 017).

Testing requirements per detection, from [DETECTION-COVERAGE.md](DETECTION-COVERAGE.md) section 5 and [SECURITY-VALIDATION.md](SECURITY-VALIDATION.md): positive fixture, benign negative fixture, renamed-variant test, performance measurement, regression test. None of this infrastructure exists. The first detection cannot be accepted until the replay harness, fixture format and negative corpus exist.

## 6. Architectural gaps between storage foundation and platform

### 6.1 Defects in current code (not hypothetical)

| ID | Finding | Evidence | Consequence |
|---|---|---|---|
| X-01 | `BoundedEventBuffer` rejects new items when full, with no severity awareness | `TryEnqueue` code | A flood of low-value events displaces alerts; contradicts DATA_FLOW ("shed lowest priority first"); TIR-21 |
| X-02 | `MatterDatabase.Open` returns a public `SqliteConnection`; `AuditStore` takes one | Source | Any component with the connection can bypass `AuditStore`, drop the triggers or write directly. The triggers are an integrity aid, not a boundary (ADR-0021 says so) |
| X-03 | No file or directory ACL is applied by the storage library; any path is accepted | `MatterDatabase.Open` | Protection of the database file is left to a caller that does not exist yet |
| X-04 | Truncation of newest audit rows is undetectable; no external anchor | ADR-0021 limitation; a test documents it | TIR-14; THREAT_MODEL T14 |
| X-05 | `SecurityEvent.Trust` and `AuditRecord.Actor` are plain settable fields | Contracts | Trust and identity must be assigned by the ingest and IPC layers; the contract cannot enforce it. Needs tests when those layers exist |
| X-06 | The contract has string attributes only, with no event-kind catalogue and no process identity (PID plus start time) | `SecurityEvent` | Sensors cannot be built consistently; PID reuse breaks response targeting |
| X-07 | `AuditStore.Verify` reads the whole table | Source | Fine now; needs incremental verification before large logs |
| X-08 | A single connection object with no concurrency design | Source | A service with several writers needs a single-writer design |

### 6.2 Missing platform components

Prioritized gap list (priority is blocking power on the dependency graph, not effort):

| Priority | ID | Gap | Blocks |
|---|---|---|---|
| P0 | G-01 | No Windows service host or process model implementation | Everything |
| P0 | G-02 | Ingest pipeline: priority classes, per-producer sequence and gap accounting, enrichment hooks (fixes X-01) | TIR-01 to 10, 21 |
| P0 | G-03 | Event and alert store, retention, storage facade, ACL, audit anchor (X-02 to X-04) | TIR-14, 18, 21 |
| P0 | G-04 | Sensor capability matrix verified on Windows 11 (ADR-0003 spike) and decisions on missing sources | All detections |
| P0 | G-05 | Authenticated IPC with command registry, anti-replay and rate limits (ADR-0015 plus new design) | TIR-14, 19, UI |
| P0 | G-06 | Validation infrastructure: fixture format, replay harness, negative corpus, reference machine, lab | Any detection claim |
| P1 | G-07 | Detection engine execution model: stateful windows, correlation, native rule format, per-rule budgets (extends ADR-0011) | TIR-01 to 13 |
| P1 | G-08 | Process identity and lineage model (X-06) | TIR-05, 07, 08, 19 |
| P1 | G-09 | Service identity and privilege per component (SYSTEM or virtual account is left open in ADR-0001) | TIR-14, 19 |
| P1 | G-10 | Signed policy, trust root and key custody (unresolved in ADR-0006) | TIR-14, 15, 22 |
| P1 | G-11 | Response safety framework (section 9) | TIR-19 |
| P1 | G-12 | Self-protection: watchdog, ETW session health, service ACLs | TIR-14 |
| P1 | G-13 | Threat register additions (D-08) and documentation reconciliation (D-01 to D-12) | Governance |
| P2 | G-14 | Exposure assessor and lifecycle data (TIR-04, 23) | DET-016 |
| P2 | G-15 | Evidence capture and export format (TIR-18) | Response |
| P2 | G-16 | Content and update safety implementation and fault injection (TIR-15, 22) | Updates |
| P3 | G-17 | Scope decisions: server roles, SaaS and identity ingestion, multi-endpoint export (TIR-12, 16, 17, 20) | Deferred |

## 7. Trust boundary review

Zones are those in SECURITY_BOUNDARIES (Z0 OS, Z1 service, Z2 workers, Z3 user context, Z4 external data).

| ID | Boundary | Finding | Recommendation |
|---|---|---|---|
| TB-01 | Sensor to ingest | `SecurityEvent.Trust` is set by whoever builds the event (X-05) | Ingest assigns trust from the channel and ignores the incoming value; add a test per channel |
| TB-02 | IPC to audit | `AuditRecord.Actor` is a free string | The service stamps the actor from the authenticated caller; the contract keeps the string but only the service writes it |
| TB-03 | Storage | Raw connection exposed; no ACL; triggers can be dropped by code holding the connection (X-02, X-03) | Storage facade without the connection; service-owned directory ACL; anchor outside the database |
| TB-04 | Desktop and Agent to service | Both sit in Z3 with the same trust; ADR-0015 says same-user malware can reach the user pipe | Keep the user pipe read and request-only; require an elevated admin channel for sensitive commands; justify the Agent's existence against the Desktop at implementation time (ADR-0001 gives notifications only) |
| TB-05 | ETW to pipeline | ETW is Z0 data, but fields such as command lines and file names are attacker-controlled strings | Treat all event strings as hostile when stored, rendered and matched; encode on output; bounds already exist in the validator |
| TB-06 | Workers | Entropy, hashing and signature checks need read access to arbitrary files, but SECURITY_BOUNDARIES says workers have no write outside scratch and no event-store handle | Specify how workers receive read access without broad privilege (for example the service opens the file and passes a read-only handle) |
| TB-07 | Export | Evidence and diagnostics leaving Z1 can leak personal data (THREAT_MODEL T21) | Redaction rules before any export format is fixed |
| TB-08 | Policy, rules, bundles | Hostile until verified; trust root bootstrap and key custody unresolved | P09 before any signed content ships |
| TB-09 | Service internals | Sensors, engine and response executor share one SYSTEM-level process; compromise of one grants all privileges | P08 decides privilege separation and whether the response executor needs its own boundary |
| TB-10 | Validation hooks | A synthetic-event injector for tests is itself an unauthenticated ingest path if it ships | Compile it out of release builds or require a test-only signed key; add a test that the release build has no such channel |

## 8. Recommended milestone

### Milestone 3: service host and loss-accounted ingest spine

Objective: create the runnable skeleton that every later capability depends on, without sensors, detections, IPC or response, and fix the two code defects X-01 and X-02.

Preconditions (owner decisions, not actions taken here): PR #4 and PR #5 merged to `main`; ADR drafts P02, P04 and P08 reviewed and accepted. This audit does not rewrite Milestones 1 or 2.

Scope:

1. `Matter.Service`: generic host that runs in console mode and as a Windows service; wires `HealthAggregator`; writes service start, stop and degradation to the audit store.
2. Priority-aware, loss-accounted ingest: new type alongside `BoundedEventBuffer` (not replacing it), at least three priority classes, per-class drop counters, per-producer sequence-gap detection.
3. Event store table, bounded retention, and a storage facade that does not expose the connection.
4. Service data directory created with an owner-only ACL.
5. Fault tests and a benchmark baseline recorded with environment metadata.

Acceptance criteria (each pass or fail):

| ID | Criterion | How measured |
|---|---|---|
| AC-1 | Under a synthetic overload of at least 10 times consumer capacity, 100 percent of High and Critical events are retained while the buffer sheds only lower classes | Unit test with deterministic producers; assert counts per class |
| AC-2 | Drop counters per class equal injected minus accepted exactly | Same test, exact equality |
| AC-3 | An injected sequence gap of N missing events from one producer is reported as exactly N | Unit test |
| AC-4 | The service starts, reports Healthy, stops cleanly, and the lifecycle appears in the audit chain with `Verify` succeeding | Integration test on the Windows CI runner; if the runner cannot install services, run on a lab VM and record that result instead |
| AC-5 | A forced storage failure (read-only file, corrupt database) produces Degraded or Unhealthy within one health interval and never a crash or a Healthy report | Fault-injection tests |
| AC-6 | The public API of the storage assembly exposes no `SqliteConnection`; enforced by an architecture test | Reflection test fails if a public member exposes the type |
| AC-7 | The data directory DACL grants access only to SYSTEM, Administrators and the service identity; verified by reading the DACL | Windows CI test |
| AC-8 | Event retention keeps the store at or under the configured row cap; excess rows are removed oldest first, never audit rows | Test with cap of 1,000 and 5,000 inserts |
| AC-9 | Idle service working set and idle CPU measured and recorded against P-1 (under 100 MB and under 1 percent), with environment metadata. Result may exceed the target; the criterion is that it is measured and published | Benchmark output stored in the repository |
| AC-10 | Throughput baseline recorded for validate, enqueue and persist: events per second and p99 latency; no pass threshold until the reference machine is agreed | Benchmark output |
| AC-11 | No sensor, detection, IPC, UI or response code is added; the catalogue marks nothing beyond Prototype; `tools/feature_catalogue.py check`, `dotnet format --verify-no-changes`, build and all tests pass | CI |
| AC-12 | Documentation lists known limits, including that the audit chain truncation gap remains until the anchor ADR is implemented | Review |

Risks: Windows service testing on hosted runners may require rights the runner lacks; SQLite single-writer throughput may become a bottleneck; the service identity decision (P08) may force rework if made late.

### After Milestone 3 (sequence only, each needing its own approval)

M4 authenticated IPC and command registry; M5 sensor capability spike and verified matrix (no detections); M6 validation harness (fixtures, replay, negative corpus); M7 first detection slice built on synthetic events and replay, then on the verified sensor. This order is a proposal.

## 9. Response mechanism review

| Mechanism | Safety risk | Least privilege | Recoverability | Required control, not yet designed |
|---|---|---|---|---|
| Suspend process (RAN-006) | Suspending a critical or interactive process can hang the system or user session; PID reuse can target the wrong process | Needs elevated handle rights | Resume, if the process still exists | Identify by PID plus start time (G-08); critical-process denylist; never act on MATTER or protected processes; resume timeout; rate limit |
| Terminate process | Data loss in the target, no undo | Same as above | None | Only after suspend and an approved plan, never automatic by default |
| Quarantine file | May quarantine a legitimate file | Needs access to arbitrary paths | Restore from the quarantine | Move not delete, protected store, hash recorded, restore needs administrator (SECURITY_BOUNDARIES) |
| Network isolation (NET-010) | Locks the user or a remote administrator out; the release timer lives in the service, so a crashed service can leave isolation active | Admin rights for WFP | Timer release, manual release | Dead-man release independent of the service process; always-permit rules for recovery paths; documented manual release (P07) |
| Persistence removal | Removing a legitimate startup entry | HKLM and service control | Backup then restore | Backup before removal (T6 mitigation); plan and audit first |
| Shadow-copy restore (RAN-009) | Overwrites newer user data | Volume access | Depends on prior state | Restore to an alternate location by default; never overwrite without confirmation |
| Settings and exclusions | Dangerous exclusions weaken protection | Administrator via admin pipe | Old value in audit | Reject dangerous exclusions (THREAT_MODEL T18); log old and new values |
| Automatic action by policy | Compounded false positives | Service | Varies | Signed policy classes, confidence thresholds, action caps per interval, stop and alert when exceeded |
| AI-influenced action | Prompt injection, wrong advice | none | n/a | AI is advisory and never invokes actions (already a project rule) |

Honest limit: with no kernel driver (ADR-0005) response begins after the behaviour is observed. For ransomware, files may be lost before suspension. The acceptable loss window has to be measured, not claimed (a candidate metric for a later milestone: files modified before suspension in the lab simulator).

## 10. Evidence-based readiness assessment

| Question | Assessment | Evidence |
|---|---|---|
| Is there a working endpoint security capability? | No | No service, sensor, engine or response code exists |
| Are the foundations sound as far as they go? | Yes, with two defects | 109 tests pass; CI green on all PRs; defects X-01 and X-02 |
| Are the threat requirements implemented? | 0 of 23 | Section 4 |
| Are the planned detections implementable now? | 0 of 17 | Section 5 |
| Is the design sufficient to begin building detections? | No | No verified telemetry, no engine model, no validation harness |
| Are the documents trustworthy? | Mostly, with listed errors | Section 3 |
| Is the proposed Milestone 3 well-defined and measurable? | Yes | Section 8 |

Overall: foundation stage (Phase 1 of ROADMAP, partially complete). The product is not yet an endpoint security product and should not be described as one.

Exact recommended next milestone: Milestone 3, "Service host and loss-accounted ingest spine", with acceptance criteria AC-1 to AC-12 above, after PR #4 and PR #5 are merged and ADR drafts P02, P04 and P08 are accepted.

## 11. Limits of this audit

Code review covered the M2 branch fully but was not a line-by-line security review of the dependencies. No Windows runtime behaviour was tested beyond the existing CI. Telemetry feasibility is reasoned from ADR-0003 and the catalogue, not measured. The ATT&CK check covers technique existence and revocation, not whether a mapping is semantically right. Items marked "to verify" remain unverified.
