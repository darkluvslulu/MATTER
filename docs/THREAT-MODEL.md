# Threat-informed requirements (addendum to the threat model)

Status: proposed, awaiting review. First edition 2026-12-09.

This file is an addendum to the existing [THREAT_MODEL.md](THREAT_MODEL.md), which remains the STRIDE register (T1 to T21) and is not replaced. The hyphenated name `THREAT-MODEL.md` follows the engineering directive; two similarly named files is an awkward result and a rename or merge should be decided in review. Until then: `THREAT_MODEL.md` holds the adversary and STRIDE register, this file holds requirements derived from real incidents in [THREAT-RESEARCH.md](THREAT-RESEARCH.md).

## 1. ATT&CK version pinning and a defect found in the existing model

Pinned version: MITRE ATT&CK Enterprise v20.1 (current as of 2026-10-13 per the [ATT&CK version history](https://attack.mitre.org/resources/versions/), checked 2026-12-09).

Identifiers below were checked against [attack.mitre.org](https://attack.mitre.org/) on 2026-12-09. Two renumberings affect existing documents:

| Older ID in existing documents | Current ATT&CK v20.1 |
|---|---|
| T1070.001 Clear Windows Event Logs | [T1685.005 Clear Windows Event Logs](https://attack.mitre.org/techniques/T1685/), under T1685 Disable or Modify Tools |
| T1574.002 DLL Side-Loading | merged into [T1574.001 Hijack Execution Flow: DLL](https://attack.mitre.org/techniques/T1574/001/) |

The existing THREAT_MODEL.md cites T1562.001 and T1070 for tamper and log-removal threats (T9, T12, T13, T18). T1562 still exists in v20.1 for several sub-techniques, but disabling security tools now sits under T1685. These references should be re-verified in a separate documentation change; this addendum does not edit the existing file. Mappings are an index into the framework, not evidence of coverage.

## 2. Scope and honesty rules

- MATTER is a Windows 11 endpoint product. It sees host behaviour, not identity-provider, SaaS, network-device or supplier compromise.
- A requirement listed here is a requirement, not a capability. The status of each is in DETECTION-COVERAGE.md and the feature catalogue. Nothing is implemented unless that file says so.
- No requirement may be satisfied by static indicators alone (hashes, file names, domains, IPs, kill-switch domains).
- No destructive action without explicit policy and safety controls (section 6).

## 3. Threat-informed requirements

Columns: the incidents that motivate it, existing catalogue features that cover or partly cover it (from [FEATURE_CATALOGUE.md](FEATURE_CATALOGUE.md)), and the gap.

| ID | Requirement | Motivating incidents | Existing features | Gap to resolve through a reviewed proposal |
|---|---|---|---|---|
| TIR-01 | Detect ransomware-like activity by correlated behaviour: write rate, entropy change, rename/extension change, ransom-note creation, canary file touch, multiple directories, from one process tree | INC-001, 002, 005, 009, 010, 012, 019 | RAN-001, RAN-002, RAN-003, RAN-004, RAN-006, RAN-010 | Correlation across signals and the false-positive study |
| TIR-02 | Detect interference with recovery: shadow copy deletion, backup service stop, boot-recovery changes, backup-target tamper | INC-001, 002, 010 (design assumption beyond Kaseya) | RAN-005, RAN-007 | Process-lineage context and benign-admin baseline |
| TIR-03 | Detect worm-like network behaviour: one process fanning out SMB/RPC connections to many hosts, remote service creation, unexplained SMB client activity | INC-001, 002 | NET-009, NET-001 | Fan-out threshold design; ETW network visibility is limited without a filter driver (ADR-0004 keeps WFP user-mode only) |
| TIR-04 | Report exposure that enables worms: SMBv1 enabled, SMB reachable, unsupported OS, missing critical updates, unneeded listening services | INC-001, 002, 007, 008 | SYS-004, SYS-005, SYS-006, NET-008 | SMBv1 and exposure audit is not a distinct catalogue feature; the data source for patch state must be decided |
| TIR-05 | Recognise remote execution and service abuse: services created from remote admin shares, PsExec-like patterns, remote WMI, remote scheduled tasks | INC-001, 002, 010 | SYS-013, NET-009, BEH-003 | Event-source choice (ETW vs Security log); remote versus local origin attribution |
| TIR-06 | Detect credential theft: LSASS handle access, NTDS/SYSTEM hive copying, token duplication, infostealer behaviour | INC-002, 003, 005, 006, 007, 014 | IDP-002, IDP-003, IDP-008, WEB-009 | Handle-open visibility needs a supported sensor (ETW threat-intelligence provider requires protected-process access; to be researched) |
| TIR-07 | Detect living-off-the-land abuse using context, not single events: `certutil`, `ntdsutil`, `netsh portproxy`, `wmic`, `rundll32`, PowerShell | INC-002, 003, 007, 010, 014 | BEH-001, BEH-003, EDR-007 | Rule set plus baselining (BEH-011) with FP budget |
| TIR-08 | Persistence and privilege escalation: services, scheduled tasks, DLL search-order and sideloading, WMI, new local admins | INC-002, 003, 008, 010, 011, 019 | SYS-002, SYS-013, IDP-004, BEH-006 | Sideloading detection logic (signed host executable plus unexpected DLL path) |
| TIR-09 | Command and control and tunnelling: reverse proxies, port proxies, beaconing, DNS anomalies | INC-003, 011, 014 | NET-005, NET-006, NET-007, NET-001 | Tunnelling tool behaviours without relying on names |
| TIR-10 | Data staging and exfiltration: large archive creation, unusual large outbound transfer from servers or sensitive hosts | INC-004, 005, 007, 008 | EDR-004, NET-001 | No exfiltration-specific catalogue feature; needs a proposal with a baseline method |
| TIR-11 | Software supply-chain integrity: trusted updater or signed process behaving anomalously; signed does not mean safe; MATTER's own updates verified | INC-002, 003, 010, 011 | SYS-009, MTP-005, TI-001 | Behavioural trust model for vendor-signed processes |
| TIR-12 | Web shell and server-role behaviour: web server worker spawning interpreters, new script files in web roots | INC-004, 007, 008 | BEH-003 | Server-role profile is outside current Windows 11 scope; needs an explicit scope decision |
| TIR-13 | Defence evasion visibility: Defender exclusions or disablement, event-log clearing, audit policy changes | INC-010, 014 | SYS-001, SYS-003, SYS-006, MTP-012 | Event 1102 / log-clear monitoring |
| TIR-14 | Self-protection and resilience of MATTER (section 5 below) | INC-010, 014, 016 | SYS-003, SYS-008, SYS-014, SYS-015, PRF-007 | Per-control tests |
| TIR-15 | Content and update safety: schema and bounds validation at build and runtime, staged rollout, rollback, never prevent boot, fail safe | INC-016 | SYS-009, MTP-005, TI-001 | A content-update safety ADR and fault-injection tests |
| TIR-16 | State plainly what is outside scope (identity provider, SaaS, supplier, network devices) and provide evidence export for those who can act | INC-005, 006, 012, 013, 015, 017 | EDR-009, TI-009 | Scope statement in product materials |
| TIR-17 | Social-engineering outcomes: detect the follow-on host behaviour (remote-access tools installed, new admin sessions) and say that the initial step is out of scope | INC-012, 013 | BEH-003 | None beyond TIR-16 |
| TIR-18 | Evidence preservation during response: snapshot process tree, handles, network state and affected files before remediation; hashes and manifest; read-only evidence | INC-009, 018, 019 | RAN-010, EDR-009, EDR-012 | Order of operations and storage protection |
| TIR-19 | Containment and recovery without cloud: isolate host (timed, reversible), suspend process, restore from quarantine/shadow copies where safe | INC-001, 009, 018, 019 | NET-010, RSP-001 to RSP-011, RAN-009 | Safe-recovery workflow and policy gating (section 6) |
| TIR-20 | Cross-endpoint correlation where telemetry exists | INC-001, 010 | EDR-011, TI-009 | Fleet view is not in scope for the local-first product; define an export contract first |
| TIR-21 | Resource exhaustion and telemetry flooding resilience | INC-016 (operational), design | PRF-001, EDR-002, EDR-011 | Bounded buffer exists; flood tests required |
| TIR-22 | Rollback and downgrade protection for software and content | INC-016, design | SYS-009, TI-001 | Monotonic version design |
| TIR-23 | Vulnerability and exposure assessment from software inventory | INC-001, 007, 008, 011 | SYS-004, SYS-005 | Vulnerability data source and offline update path |

## 4. WannaCry-derived requirements

WannaCry is the foundational case. The directive's ten expectations map as follows, each marked with current status.

| Expectation | Requirement | Status |
|---|---|---|
| Ransomware-like file activity | TIR-01 | Planned (DET-001); only the event schema exists |
| Suspicious SMB and propagation | TIR-03 | Planned (DET-004); depends on network telemetry decision |
| Vulnerable or needlessly exposed services | TIR-04, TIR-23 | Planned (DET-016) |
| Correlate processes, files, connections | TIR-01, TIR-03, EDR-004 | Not started; needs event pipeline |
| Remote service and process activity | TIR-05 | Planned (DET-005) |
| Interference with recovery | TIR-02 | Planned (DET-002) |
| Multi-endpoint activity where telemetry exists | TIR-20 | Not started; export contract first |
| Rapid containment without cloud | TIR-19 | Not started; NET-010 depends on WFP user-mode design (ADR-0004) |
| Preserve forensic evidence | TIR-18 | Not started |
| Safe recovery workflows | TIR-19 | Not started |

Static indicators from WannaCry (hashes, file names, the kill-switch domain, the dropped service name as the sole indicator) must not be the basis of any detection. They may be used only as test fixtures to confirm that behavioural detection also fires on a renamed variant.

## 5. Resilience and trust boundaries (directive section 6)

The privileged service independently validates every request. The UI is never an authority. Core protection works offline. Controls required, with the threat each answers and current status:

| Control | Threat | Basis | Status |
|---|---|---|---|
| Tamper-resistant configuration: signed, versioned policy; admin-only change path; change audit | Tampering with security configuration (T12) | SYS-015 | Not started |
| Service protection: restrictive service ACLs, recovery actions, watchdog, protection-state reporting that turns visibly Degraded | Disabling protection components (T9) | SYS-003, SYS-008, PRF-007 | Health contracts exist (Matter.Contracts/Diagnostics on the M1 branch); watchdog not started |
| Authenticated IPC: named pipe with explicit ACL, caller identity from the OS, default-deny commands, schema validation, per-caller rate limits | Unauthorised privileged IPC (T11) | ADR-0015, SYS-014 | Not started |
| Anti-replay: per-session nonce and monotonic counter on privileged requests; short validity window | Forged or replayed messages | New requirement | Not started; needs a design review |
| Audit integrity: append-only, hash-chained, with periodic anchor outside the database | Audit modification or truncation (T14) | EDR-003, RSP-007 | Hash chain implemented on the M2 branch; anchoring not designed; known truncation gap |
| Update trust: signed bundles, separate signing key, monotonic versions, no downgrade, atomic swap, fallback | Malicious update, rollback (T10) | ADR-0006 | Not started |
| Dependency trust: central versions, lock files, locked CI restore, audit, pinned actions | Dependency compromise (T15) | Existing | In place; pinning on the M1 branch |
| Flood resistance: bounded queues, explicit drop counters, backpressure | Resource exhaustion, telemetry flooding (T17) | PRF-001, EDR-011 | BoundedEventBuffer exists |
| Local privilege escalation review: minimal service surface, parsers in low-privilege workers | LPE through MATTER (T3, T16) | Existing | Not started |
| UI compromise containment: UI holds no secrets; every privileged action is re-authorised by the service | UI as an attack path | ADR-0017 | Not started |
| Content safety (INC-016): validate on build and at load, staged rollout, last-known-good, never block boot | Bad update outage | TIR-15 | Not started |

Honest limit (unchanged from THREAT_MODEL.md): against administrator-level or kernel-level attackers a user-mode product cannot guarantee prevention. MATTER aims to detect tampering and to fail visibly.

## 6. Safety rules for response actions

Applies to every automatic or semi-automatic action in RSP-* and RAN-006.

1. Policy first: an action class (suspend process, quarantine, isolate, delete, restore) runs automatically only if a signed policy allows that class for that detection with defined confidence and scope. Default is plan-and-confirm (RSP-001, RSP-008).
2. Audit before action: write the audit record before executing a destructive step, and a second record with the outcome.
3. Reversible by default: suspend before terminate; quarantine with undo before delete; timed network isolation with automatic release and an always-open path for MATTER and recovery.
4. Critical-process guard: never act on protected system processes or MATTER itself; refuse on ambiguity.
5. No silent remediation by AI: model output is advisory and cannot invoke actions.
6. Evidence first: capture evidence before changing state (TIR-18) unless the action is an emergency containment documented in the plan.
7. Fail safe: on error, do nothing destructive, report, and keep the host usable.
8. Rate and blast limits: cap the number of actions per interval; stop automatic response and alert when exceeded.
9. Test with synthetic and benign artefacts only (SECURITY-VALIDATION.md).

## 7. Follow-up decisions that need their own reviewable ADRs

None of these are decided here.

1. Network telemetry source for worm and SMB detection without a custom driver (ETW network providers versus WFP audit events).
2. Server-role scope (web shell and server worker detections) versus Windows 11 only.
3. Handling of credential-access telemetry that needs protected-process or ETW threat-intelligence access.
4. Content-update safety and staged rollout design.
5. Anti-replay design for privileged IPC.
6. Audit anchoring outside the database.
7. Whether and how MATTER ingests identity or SaaS audit logs (would widen the threat model and trust boundaries).
8. Export contract for multi-endpoint correlation.
9. Documentation housekeeping: resolve the `THREAT_MODEL.md` / `THREAT-MODEL.md` naming and update ATT&CK IDs in existing documents.
