# Detection coverage
Status: proposed, awaiting review. First edition 2026-12-09.
**Current state: no detection is implemented.** Every row below is Not implemented. Nothing in this file is evidence of protection, and MATTER makes no detection or parity claims. ATT&CK IDs are mapping labels from v20.1 (see [THREAT-MODEL.md](THREAT-MODEL.md)); items marked verify have not yet been re-checked against v20.1. Rows reflect design intent derived from [THREAT-RESEARCH.md](THREAT-RESEARCH.md); where a behaviour is not stated in the fetched sources it is a design assumption.
## Standard required for every detection (directive section 5)
A detection may move from Not implemented only when its entry has: threat rationale; ATT&CK mapping; required telemetry; logic and version; positive tests; benign negative tests; false-positive considerations; performance measurement; limitations; response recommendation; and regression tests. Prefer correlated behaviour to single events. Static indicators must not be the sole logic. A detection is a separate reviewable change with its own tests, listed in the feature catalogue.
## Entry template
```
ID / name / version
Status: Not implemented | Prototype | Tested | Released
Threat rationale and incidents
ATT&CK mapping
Required telemetry and source
Logic (versioned)
Positive tests (ATTACK-SCENARIOS.md ref)
Benign negative tests
False-positive considerations
Performance measurements (CPU, memory, latency, events/s)
Limitations
Response recommendation (advisory; policy-gated)
Regression tests
```
## Planned detections
| ID | Name | Req | Incidents | ATT&CK | Telemetry needed | Planned logic (summary) | FP risks | Status |
|---|---|---|---|---|---|---|---|---|
| DET-001 | Mass file modification consistent with encryption | TIR-01 | INC-001,002,009,010,012,019 | T1486 | File create/write/rename events with process identity, size, entropy sample | One process tree rewrites many files across directories in a short window with entropy rise and rename/extension change, optionally a canary touched | Backup, compression, installers, disk encryption tools, build systems | Not implemented |
| DET-002 | Recovery interference | TIR-02 | INC-001,002,010 | T1490 | Process creation with command line, service control events, VSS API calls | Shadow-copy deletion, backup service stop, or recovery-configuration change by a non-admin-tool lineage, especially near DET-001 signals | Legitimate admin maintenance, backup software | Not implemented |
| DET-003 | Raw disk or boot-record write | TIR-01 | INC-002 | T1561.002 | Handle open on physical drive, write events | Non-system process writes to a physical drive or boot region | Disk tools, imaging, installers | Not implemented |
| DET-004 | SMB/RPC scan fan-out | TIR-03 | INC-001,002 | T1210, T1021.002 | Per-process outbound connection events (source of telemetry undecided, see THREAT-MODEL section 7) | One process connects to many distinct hosts on SMB/RPC ports in a window | Inventory scanners, file-sync clients, AV scanners | Not implemented |
| DET-005 | Remote service installation and execution | TIR-05 | INC-001,002,010 | T1569.002, T1021.002 | Service install events, process creation from service, share access | Service created whose binary was written via admin share, or PsExec-like pattern, with remote origin | Legitimate IT tooling, deployment systems | Not implemented |
| DET-006 | Ransom note and canary activity | TIR-01 | INC-001,009,010 | T1486 | File create events; canary placement | Same text file created across many directories, or canary file modified/renamed | Template deployment | Not implemented |
| DET-007 | Credential store and LSASS access | TIR-06 | INC-002,003,005,014 | T1003.001, T1003.003 | Process handle access, file access to NTDS/SAM/SYSTEM | Non-allowed process opens LSASS with read memory, or copies NTDS/SYSTEM hives | Other security tools, crash dumpers, backup | Not implemented |
| DET-008 | Living-off-the-land chains | TIR-07, TIR-09 | INC-002,003,007,010,014 | T1218, T1105, T1090, T1572 | Process creation with parent and command line | Context chains, e.g. certutil decode then execute, netsh portproxy plus service, wmic remote process | IT automation; single events are not alerting | Not implemented |
| DET-009 | Server worker spawning interpreter | TIR-12 | INC-004,007,008 | T1505.003, T1190 | Process creation, file creation in web roots | Web server worker process spawns shell/script interpreter or new script appears in a web root | Legitimate CGI, deployment | Not implemented |
| DET-010 | Archive and exfil staging | TIR-10 | INC-004,005,007,008 | T1560.001, T1041 | File creation, process creation, outbound byte counts | Large archive created in unusual path followed by large outbound transfer | Backups, sync clients | Not implemented |
| DET-011 | Trusted-process anomaly and DLL sideload | TIR-08, TIR-11 | INC-003,010,011 | T1574.001, T1195.002 | Image load events, signature info, child processes | Signed vendor process loads an unsigned or out-of-place DLL, or spawns unexpected children | Software with plug-ins; update installers | Not implemented |
| DET-012 | Defender disable or exclusion before execution | TIR-13 | INC-010 | T1685, T1562.001 (verify) | Registry and Defender event changes; PowerShell command lines | Real-time protection disabled or exclusion added shortly before an unknown binary runs | Admin configuration | Not implemented |
| DET-013 | Remote execution via WMI/token abuse | TIR-05 | INC-002,010,014 | T1047, T1550 | WMI activity events, logon events, process lineage | WmiPrvSE spawns shell from remote origin; token reuse across sessions | Management tools | Not implemented |
| DET-014 | Log clearing and credential-database copy | TIR-13, TIR-06 | INC-002,014 | T1685.005, T1003.003 | Event 1102/104, file copy events | Security log cleared, or ntdsutil/vss copy of NTDS | Log maintenance | Not implemented |
| DET-015 | Infostealer and credential-store access | TIR-06 | INC-005,006 | T1555 (verify), T1528 | File access to browser/credential stores, process identity | Unknown process reads browser credential stores then connects outbound | Browsers, password managers, backup | Not implemented |
| DET-016 | Exposure audit | TIR-04, TIR-23 | INC-001,002,007,008,011 | (assessment, not an ATT&CK detection) | Registry/feature state, installed software and update state | SMBv1 enabled, unsupported OS, exposed services, missing critical updates | None; assessment only | Not implemented |
| DET-017 | Correlated baseline anomaly | TIR-07, TIR-20 | INC-003,014 | Multiple | Behavioural baseline over process, file, network | Rare-for-this-host behaviour combined across categories | High; requires baselining before any alert | Not implemented |

Positive tests, negative tests, performance results and response recommendations are blank for every row. They are defined per detection when it is proposed.

## Coverage by incident

Meaning: Directly addressable means endpoint behaviour could in principle be detected once implemented. Partial means only late-stage or follow-on behaviour is visible. Outside means the compromise happens in identity, SaaS, supplier or network systems MATTER cannot see. Implemented coverage is none for every incident.

| Incident | Directly addressable (planned) | Partial | Outside endpoint visibility |
|---|---|---|---|
| INC-001 WannaCry | DET-001, 002, 004, 005, 006, 016 | exploit step itself | Patch management, network segmentation |
| INC-002 NotPetya | DET-001, 002, 003, 005, 007, 013, 014 | trojanised update delivery (DET-011) | Supplier compromise |
| INC-003 SolarWinds | DET-008, 011 | credential and tunnelling behaviours | Build-system integrity, cloud identity abuse |
| INC-004 MOVEit | DET-009, 010 | server-side exploitation | Vendor patching; SQL injection in application |
| INC-005 Change Healthcare | DET-007, 010, 015 | late-stage ransomware | Missing MFA on remote access |
| INC-006 Snowflake | DET-015 (credentials theft on endpoints) | none | Cloud account use; customer MFA |
| INC-007 Exchange | DET-009, 008, 010, 016 | exploit | Internet-facing server patching |
| INC-008 Log4Shell | DET-009, 016 | exploit | Library inventory in servers and appliances |
| INC-009 Colonial Pipeline | DET-001, 006 | IT-side impact only | Operational technology; business decision to halt |
| INC-010 Kaseya VSA | DET-001, 002, 005, 011, 012 | updater abuse | Vendor server compromise |
| INC-011 3CX | DET-011, 008 | trojanised installer | Upstream build compromise |
| INC-012 MGM | DET-017 (follow-on) | none | Help-desk social engineering, identity provider |
| INC-013 Caesars | same as INC-012 | none | Same |
| INC-014 Volt Typhoon | DET-008, 007, 014, 017 | edge devices out of reach | Network devices, router compromise |
| INC-015 Salt Typhoon | none directly | none | Telecom infrastructure |
| INC-016 CrowdStrike | not a detection: TIR-15 content safety | n/a | Vendor release process |
| INC-017 Salesloft/Drift | none | none | OAuth tokens in SaaS |
| INC-018 JLR | DET-001 (if ransomware) | unknown | Cause not established in fetched sources |
| INC-019 Collins | DET-001 (if ransomware) | unknown | Supplier-system attack |
| INC-020 to 022 Woolworths, Australia Post, Megaport | not assessed | not assessed | Incidents are recent; cause not established |

The incident labels INC-018 to INC-022 depend on press reports; statements about cause are not made. See evidence files in [threat-research/evidence](threat-research/evidence/).

## Honest blind spots

Cloud and identity-provider compromise, help-desk fraud, OAuth token abuse, network-device and telecom compromise, and supplier build compromise are not addressed by endpoint telemetry. Kernel-level and administrator-level attackers can blind a user-mode agent (see THREAT_MODEL.md). Variants that avoid every behaviour listed are possible. Mass-encryption detection is inherently late-stage and files may already be lost; the response rows aim to limit that.
