# Threat Model

Method: STRIDE per boundary, with MITRE ATT&CK for adversary behaviour (technique IDs below are drawn from ATT&CK Enterprise; verify against the version used at implementation time). Assets: integrity of detection and verdicts, event store, quarantine vault, update channel, user data, host availability.

Adversaries: A1 commodity malware running as the user; A2 malware with administrator rights; A3 targeted attacker aiming to evade or disable MATTER; A4 supply-chain attacker (dependency, build, update); A5 local low-privileged user attacking the service; A6 hostile content aimed at MATTER's parsers.

Explicit limitation: against A2 or kernel-level attackers a user-mode product cannot guarantee prevention. MATTER aims to detect tampering and to fail visibly.

## Threat register

| ID | Threat | Adversary | ATT&CK reference | Mitigations (design) | Residual risk | Features |
|---|---|---|---|---|---|---|
| T1 | Malware execution | A1 | T1204 User Execution | Download and file scanning, MOTW, behavioural rules; detection not prevention | No pre-execution blocking | MTP-001, WEB-004 |
| T2 | Ransomware encryption | A1 | T1486 Data Encrypted for Impact | Rate and entropy detection, canaries, suspension, VSS tamper alerts | Detection lag causes some file loss | RAN-* |
| T3 | Privilege escalation via MATTER | A5 | T1068 | Minimal service surface, ACLs, authorisation per command, workers for parsers | Unknown bugs | SYS-014 |
| T4 | Credential theft | A1, A2 | T1003 OS Credential Dumping, T1555 | LSASS access monitoring, browser store access alerts | Cannot block | IDP-002, WEB-009 |
| T5 | Process injection | A1, A2 | T1055 | ETW indicators where supported, RWX region checks; documented gaps | Limited visibility without PPL | BEH-006, BEH-008 |
| T6 | Persistence | A1, A2 | T1547, T1053, T1543, T1546.003 | Enumeration and change monitoring; backup before removal | Novel mechanisms | SYS-001, SYS-002, SYS-013 |
| T7 | Malicious network connection / C2 | A1 | T1071, T1573 | Connection inventory, indicator feeds, beaconing | Encrypted C2 to new infrastructure | NET-* |
| T8 | Exploit attempts | A1 | T1203 | Child-process rules, mitigation reports; no exploit prevention claim | Limited | BEH-003, SYS-011 |
| T9 | Tampering with security services | A2 | T1562.001 Impair Defenses | Service ACL, recovery, watchdog, ETW session health, integrity manifest, visible Degraded state | Admin can stop service | SYS-003, SYS-008 |
| T10 | Compromised update | A4 | T1195 Supply Chain | Signed bundles with separate key, monotonic versions, atomic swap, fallback | Key compromise | MTP-005, TI-001, SYS-009 |
| T11 | IPC abuse | A1, A5 | T1559 | ACL pipe, caller identity, default-deny commands, schema validation, rate limits | Same-user malware can request allowed actions | SYS-014 |
| T12 | Malicious configuration change | A1, A2 | T1562 | Signed policy, admin-only pipe, audit of changes, dangerous-exclusion rejection | Admin attacker | SYS-015, MTP-012 |
| T13 | Telemetry manipulation (forged or dropped events) | A1, A2 | T1070 Indicator Removal | Event validation, trust levels, sequence numbers, loss counters, hash chain | Dropped upstream ETW events | EDR-001, EDR-011 |
| T14 | Local database tampering | A2 | T1565 Data Manipulation | Protected ACL, hash chain verification, backups | Detect-only | EDR-003 |
| T15 | Supply-chain compromise of dependencies/build | A4 | T1195.001/.002 | Minimal dependencies, central versions, lock files, locked restore in CI, vulnerability audit, pinned actions, provenance | Zero-day in dependency | DEPENDENCY_POLICY |
| T16 | Hostile content exploits parsers | A6 | T1203 | Isolated workers, resource limits, fuzzing, memory-safe managed parsers where possible | Native YARA-X exposure | MTP-004, FI-002 |
| T17 | Decompression bomb / resource exhaustion | A6 | T1499 | Bounded extraction, scan timeouts, bounded queues | Residual slowdown | MTP-007, PRF-001 |
| T18 | Evasion by exclusions or allow-lists | A3 | T1562.001 | Dangerous exclusions rejected, expiry, audit | Social engineering of users | MTP-012 |
| T19 | Prompt injection / malicious AI output | A6 | none | AI advisory only, cannot invoke actions, no secrets in prompts | Misleading summaries | TI-005 |
| T20 | False positive causes harm | n/a | none | Plan, confirm, audit, undo; critical process guardrails | Human error | RSP-* |
| T21 | Privacy leakage via telemetry or diagnostics | n/a | none | No hidden telemetry, redaction, local-only default | User-approved export | PRF-004, PRF-008 |

## Fail-safe behaviour

| Failure | Required behaviour |
|---|---|
| Service crash | SCM restart; crash loop raises Degraded; UI shows true state; no verdict cache assumed valid after unclean exit without integrity check |
| Storage failure | Switch to in-memory bounded mode, raise health event, retain alerts with priority; never block system operation; recover from backup |
| Incomplete telemetry (ETW loss) | Count and surface loss; mark affected window as incomplete in timelines |
| Threat intelligence unavailable | Continue on last good bundle; report age; never treat missing intel as Clean |
| Update interrupted or invalid | Keep previous bundle; record failure |
| Worker timeout/crash | Verdict Unknown; restart worker; blacklist the input hash temporarily |
| Policy invalid | Use last good policy |
| Clock manipulation | Version counters rather than wall time for ordering and rollback decisions |

## Review cadence

Revisit at each phase boundary and for any new privileged operation; every new feature with security impact adds or updates rows here.
