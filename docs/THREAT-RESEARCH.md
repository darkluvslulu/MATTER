# Threat research catalogue

Status: living document. First edition 2026-12-09. Owner: maintainers. Review rule: every new major incident gets an entry or an explicit "not relevant" note within one release cycle (see section 9).

This catalogue is a standing engineering input, not a one-off report. It records what real incidents show, separates evidence from interpretation, and states plainly which threats an endpoint product can address and which it cannot. It does not claim that MATTER detects, blocks or recovers from any of these incidents. Nothing described here is implemented yet; see [DETECTION-COVERAGE.md](DETECTION-COVERAGE.md) for the honest status of each planned detection.

## 1. How to read this document

Each incident has two layers, kept apart on purpose:

- Evidence: facts extracted from fetched primary or credible secondary sources, in `docs/threat-research/evidence/`. Every fact carries a link to the page that states it and a status label taken from how that source characterises it: stated by source, attributed, attacker claim, or suspected/unconfirmed.
- Analysis: this file. Lines starting "Analysis:" are MATTER's own engineering reading. They are conclusions, not facts, and can be wrong.

Addressability scale used throughout:

| Rating | Meaning |
|---|---|
| Direct | A host agent can plausibly detect or interrupt the behaviour on the endpoint |
| Partial | The endpoint sees some stage (often late) but cannot stop the root cause |
| Integration | Needs telemetry or controls outside the endpoint (identity provider, SaaS audit logs, network devices, fleet view) |
| Outside | Not preventable or detectable by an endpoint product; organisational or supplier controls decide the outcome |

## 2. Method and source standards

1. Prefer primary sources: vendor incident reports, government advisories (CISA, FBI, ACSC, NCSC, ENISA), regulator filings (SEC 8-K), national audit reports, and vendor threat intelligence (Microsoft Security, Google Threat Intelligence/Mandiant, Huntress). Use credible press only where primary detail is missing, and say so.
2. Wikipedia and aggregator sites were not used as evidence.
3. Attribution is recorded as attribution. Where a source says "attributed", "assessed", "reportedly" or "claimed", the evidence file keeps that wording and status.
4. Attacker statements are never treated as fact. Where two attacker or press accounts conflict, both are recorded.
5. Where fetched sources do not establish a field (for example initial access at JLR), the evidence file lists it under "Not established" rather than filling it from memory or inference.
6. Extraction was machine-assisted from fetched pages, then read for plausibility. Facts were not independently re-verified line by line. Treat the evidence files as a starting point for review and correct them by pull request.
7. ATT&CK identifiers used by MATTER are pinned to a version (see [THREAT-MODEL.md](THREAT-MODEL.md)); identifiers quoted from older advisories are reproduced as the source wrote them.

## 3. Incident index

| ID | Incident | Year | Primary classification | Endpoint addressability | Evidence |
|---|---|---|---|---|---|
| INC-001 | WannaCry | 2017 | Worm ransomware via SMBv1 exploit | Direct (late stages), Partial (exposure) | [evidence](threat-research/evidence/INC-001-WannaCry.md) |
| INC-002 | NotPetya | 2017 | Supply-chain delivered destructive worm | Partial | [evidence](threat-research/evidence/INC-002-NotPetya.md) |
| INC-003 | SolarWinds | 2020 | Software supply chain, then identity abuse | Partial, Integration | [evidence](threat-research/evidence/INC-003-SolarWinds.md) |
| INC-004 | MOVEit Transfer | 2023 | Zero-day in internet-facing file transfer server | Partial | [evidence](threat-research/evidence/INC-004-MOVEit.md) |
| INC-005 | Change Healthcare | 2024 | Stolen credentials, no MFA, then ransomware | Partial, Integration | [evidence](threat-research/evidence/INC-005-ChangeHealthcare.md) |
| INC-006 | Snowflake customers | 2024 | Infostealer credentials against SaaS data platform | Partial (credential theft), Integration | [evidence](threat-research/evidence/INC-006-Snowflake.md) |
| INC-007 | Exchange exploitation | 2021 | Zero-days in on-premises server, web shells | Direct (post-exploitation), Partial | [evidence](threat-research/evidence/INC-007-Exchange.md) |
| INC-008 | Log4Shell campaigns | 2021-22 | Remote code execution in a ubiquitous library | Partial | [evidence](threat-research/evidence/INC-008-Log4Shell.md) |
| INC-009 | Colonial Pipeline | 2021 | Legacy VPN credential, ransomware, precautionary shutdown | Partial, Outside | [evidence](threat-research/evidence/INC-009-ColonialPipeline.md) |
| INC-010 | Kaseya VSA | 2021 | MSP management software supply chain | Direct (on endpoints), Outside (vendor) | [evidence](threat-research/evidence/INC-010-Kaseya.md) |
| INC-011 | 3CX | 2023 | Cascading supply chain, trojanised signed installer | Partial | [evidence](threat-research/evidence/INC-011-3CX.md) |
| INC-012 | MGM Resorts | 2023 | Help-desk social engineering, then ransomware | Integration, Partial | [evidence](threat-research/evidence/INC-012-MGM.md) |
| INC-013 | Caesars Entertainment | 2023 | Social engineering of an IT vendor, data theft | Outside, Integration | [evidence](threat-research/evidence/INC-013-Caesars.md) |
| INC-014 | Volt Typhoon | 2023-24 | State actor, edge devices, living off the land | Partial, Integration | [evidence](threat-research/evidence/INC-014-VoltTyphoon.md) |
| INC-015 | Salt Typhoon | 2025 advisory | State actor in telecom network devices | Outside (network devices) | [evidence](threat-research/evidence/INC-015-SaltTyphoon.md) |
| INC-016 | CrowdStrike Channel File 291 | 2024 | Defective security-content update, no attacker | Direct (MATTER's own design) | [evidence](threat-research/evidence/INC-016-CrowdStrike.md) |
| INC-017 | Salesloft / Drift | 2025 | Stolen OAuth tokens at a SaaS supplier | Outside, Integration | [evidence](threat-research/evidence/INC-017-SalesloftDrift.md) |
| INC-018 | Jaguar Land Rover | 2025 | Cyber incident causing production shutdown | Outside (cause not established) | [evidence](threat-research/evidence/INC-018-JaguarLandRover.md) |
| INC-019 | Collins Aerospace MUSE | 2025 | Ransomware at a shared aviation supplier | Outside, Partial | [evidence](threat-research/evidence/INC-019-CollinsAerospace.md) |
| INC-020 | Woolworths | Dec 2026 | Customer database access; investigation ongoing | Unknown | [evidence](threat-research/evidence/INC-020-Woolworths.md) |
| INC-021 | Australia Post | Dec 2026 | Customer and staff data access; investigation ongoing | Unknown | [evidence](threat-research/evidence/INC-021-AustraliaPost.md) |
| INC-022 | Megaport / Latitude.sh | Dec 2026 | Server compromise at a hosting subsidiary; ongoing | Unknown | [evidence](threat-research/evidence/INC-022-Megaport.md) |

The three December 2026 Australian incidents were still developing when sources were fetched on 2026-12-09. Their cause, entry vector and scope are not established in the sources. They are included so that their lessons can be added as facts emerge, not so that conclusions can be drawn now.

## 4. Incident analyses

Each analysis follows the same fields: initial access category, weakness, boundaries crossed, execution and persistence, identity, lateral movement, network and data indicators, impact and recovery, controls that would have reduced impact, endpoint detection opportunities, blind spots, and MATTER requirements. Where a field is not established by the fetched sources it says so.

### INC-001 WannaCry (2017)

Facts (see evidence): propagation used the MS17-010 / EternalBlue SMBv1 exploit; the dropper installs as the auto-start service `mssecsvc2.0`, scans local-network ranges and port 445 and exploits SMBv1 on reachable hosts; a hard-coded domain check acted as a kill switch; the NAO reports at least 81 of 236 English NHS trusts affected and more than 19,000 appointments cancelled; NHS Digital attributed exposure to unpatched or unsupported Windows and to firewall configuration; the US Government attributed the variant to North Korea.

- Initial access category: exploitation of a remote service (network-reachable SMBv1). Phishing is reported as a possible but unconfirmed additional vector.
- Weakness: unpatched and unsupported Windows, SMBv1 enabled, SMB reachable across network segments.
- Privilege boundaries: the exploit yields SYSTEM-level execution remotely, so no user interaction or local privilege escalation is needed.
- Execution and persistence: service creation, self-propagating worker, encryption of user files.
- Identity: not established in the sources; the exploit does not depend on credentials.
- Lateral movement: self-propagating over SMB, with scanning of local-network ranges reported in the fetched sources.
- Indicators: bursts of outbound 445/139 connections, a process that is not a file server opening many SMB sessions, a new auto-start service pointing at a file in `%SystemRoot%`, mass file modification with changed extensions, deletion of shadow copies (documented widely, not covered by the fetched sources, so not asserted as a fact here).
- Impact and recovery: loss of availability across clinical systems, five acute trusts diverting patients to other emergency departments, and cancelled appointments. No NHS organisation paid, per the NAO.
- Controls that reduce impact: apply the March 2017 patch, disable SMBv1, block SMB at network boundaries, segment, replace unsupported systems, tested offline backups.
- Endpoint detection opportunities: behavioural, not signature. SMB scan fan-out from one process; service install from a non-installer parent; encryption-like write patterns; recovery tampering; host exposure findings (SMBv1 on, OS out of support, missing patch).
- Blind spots: a host without sensor coverage is a propagation path. A sensor that starts after the worm cannot see the exploit. Detection of the SMB exploit itself requires network inspection that a user-mode agent largely lacks.
- Addressability: Direct for late-stage behaviour; Partial for prevention through exposure reporting; patching is organisational.
- Requirements: TIR-01, TIR-02, TIR-03, TIR-04, TIR-05, TIR-19, TIR-20. Detections DET-001, DET-002, DET-004, DET-005, DET-006, DET-012.

Design stance from the directive: no detection may rest only on WannaCry hashes, file names, domains or the kill-switch domain. The behaviours above are what carry over to modified variants.

### INC-002 NotPetya (2017)

Facts: delivered through a compromised update of the Ukrainian accounting software M.E.Doc (backdoor in the development environment from at least April 2017); spread with EternalBlue and EternalRomance and with stolen credentials via modified Mimikatz, PsExec and WMIC; overwrote the MBR when privileged; scheduled a reboot; CISA assessed recovery as unlikely even with payment, describing it as behaving like destructive malware; US Government attributed it to the Russian military.

- Initial access category: trusted software update (supply chain).
- Weakness: trust in a vendor updater; SMBv1 patching gaps; flat networks; credentials cached in memory on many hosts.
- Boundaries crossed: user to SYSTEM to domain-wide, through stolen tokens and sessions, not only exploits.
- Execution and persistence: scheduled task for reboot, MBR overwrite; the persistence goal was destruction, not access.
- Identity: credential theft from memory, token duplication, PsExec/WMIC with harvested credentials.
- Lateral movement: SMB exploit plus credential-based remote execution; patched hosts were still reachable with credentials.
- Impact: CISA assessed file restoration as unlikely even with payment. Design assumption: backups reachable from compromised hosts are at risk.
- Controls: patching alone was insufficient; least privilege, local admin password uniqueness, blocking remote PsExec/WMI between workstations, segmentation, offline backups, restricted vendor updaters.
- Endpoint opportunities: LSASS access, token duplication, remote service/process creation from a workstation, trusted updater spawning an unexpected shell or loading new code, raw disk write attempts and MBR access by non-boot processes, scheduled reboot created by a process that is not an updater.
- Blind spots: once an agent is destroyed by MBR overwrite the host stops reporting; a trusted updater running attacker commands looks legitimate by signature. Pre-boot activity is outside user-mode visibility.
- Addressability: Partial. Prevention of the supply-chain step is not possible for a host agent.
- Requirements: TIR-05, TIR-06, TIR-08, TIR-11, TIR-18, TIR-19. Detections DET-003, DET-005, DET-007, DET-011, DET-013.

### INC-003 SolarWinds (2020)

Facts: a signed, trojanised Orion DLL; SUNBURST delayed execution 12 to 14 days, checked for security tools, and used victim-specific DNS-based command and control; CISA recorded post-compromise abuse of SAML signing certificates, service-principal credentials and federation trusts; attribution to the Russian SVR by the US Government; CISA advised treating the identity trust store as compromised where admin credentials or SAML abuse were involved.

- Initial access category: software supply chain compromise, then valid accounts and token abuse.
- Weakness: build environment compromise; code signing could not distinguish authentic from tampered builds; excessive privilege on the management server.
- Boundaries crossed: from a monitoring product's service account into identity infrastructure and cloud tenants.
- Persistence: federation trust modification, added credentials on service principals, in addition to host implants.
- Identity: the decisive stage was identity (forged tokens, stolen secrets). This is where an endpoint is least able to help.
- Endpoint opportunities: unusual outbound connections or DNS patterns from a management server; a signed process loading a changed assembly; renamed administrative tools; remote task creation; credential access on domain controllers and AD FS hosts; changes to certificate stores.
- Blind spots: the vendor binary is signed and expected to talk to the network; most of the later activity occurred in cloud audit logs, outside any endpoint.
- Addressability: Partial on-premises, Integration for cloud and identity.
- Requirements: TIR-06, TIR-07, TIR-09, TIR-11, TIR-16. Detections DET-007, DET-008, DET-011, DET-014.

### INC-004 MOVEit Transfer (2023)

Facts: CVE-2023-34362, a previously unknown SQL injection, exploited by CL0P from at least 27 May 2023 according to open-source information cited by CISA; a web shell named to look like a legitimate page; web shell could run OS commands, enumerate the database and create an admin account named "Health Check Service"; rebuilding the web server without addressing the database can leave attacker accounts.

- Initial access category: exploitation of an internet-facing application (zero-day).
- Weakness: injection flaw in a file-transfer product that holds sensitive data and sits at the edge.
- Boundaries crossed: web application to database to the host and its stored cloud credentials.
- Execution and persistence: web shell (ASPX), application-level admin account, database persistence.
- Data: bulk theft directly from the application's own database, so no "file access" pattern on user endpoints.
- Endpoint opportunities (server role): IIS worker process spawning shells or unusual children, new `.aspx` files in the application directory, outbound transfers from the server to new destinations, a new local or application account created outside change windows.
- Blind spots: data theft through the application's own legitimate query path looks like normal application activity; a zero-day offers no signature; workstation-focused endpoint policy may not be deployed on servers.
- Addressability: Partial. A server-role profile is needed; MATTER's current scope is Windows 11 endpoints, so server coverage is a scope decision to take explicitly.
- Requirements: TIR-12, TIR-10, TIR-23. Detections DET-009, DET-010.

### INC-005 Change Healthcare (2024)

Facts: compromised credentials used on a Citrix remote-access portal that had no MFA; attackers moved laterally, exfiltrated data, then deployed ransomware nine days later (testimony reported by press); ALPHV/BlackCat confirmed by UnitedHealth; the gang claimed a $22 million payment and an exit scam; clearing-house services were restored after about nine months; HHS-reported figure of around 100 million affected people (reported by The Register). How the credentials were first stolen was not established in the sources.

- Initial access category: valid accounts on an external remote service.
- Weakness: missing MFA on an internet-facing portal.
- Boundaries: external user to internal network with no second factor.
- Dwell time: nine days between access and encryption is a detection window.
- Endpoint opportunities: if agents had been present, lateral movement tooling, data staging and exfiltration, discovery commands, and pre-encryption defence evasion fall in that window. Infostealer infections on user devices that capture portal credentials are visible on endpoints.
- Blind spots: the initial login looked like a valid user. An agent cannot enforce MFA on a portal it does not control.
- Addressability: Partial (post-access behaviours, infostealers), Integration (remote-access logs, identity).
- Requirements: TIR-06, TIR-10, TIR-16, TIR-01, TIR-19. Detections DET-001, DET-006, DET-014, DET-015.

### INC-006 Snowflake customers (2024)

Facts: Mandiant traced the campaign to stolen customer credentials, often years old, from infostealer malware on devices including contractor systems used for personal activity; accounts lacked MFA and network allow lists; no evidence that Snowflake's own enterprise environment was breached; roughly 165 organisations notified; actor used VPN IPs and standard database tools, and a custom reconnaissance utility.

- Initial access category: valid accounts, credentials from infostealers.
- Weakness: no MFA, long-lived credentials, no network restriction.
- Endpoint-addressable part: the infostealer on a user's or contractor's device. Detection opportunities include credential-store access by unexpected processes, known-pattern stealer behaviour (browser profile database reads, archive and upload), pirated-software installers, and exposure checks.
- Not endpoint-addressable: a stolen password used from a VPN against a SaaS tenant. This needs identity-provider and SaaS controls.
- Addressability: Partial for the root cause on the endpoint, Integration for the rest.
- Requirements: TIR-06, TIR-16. Detections DET-007, DET-015.

### INC-007 Exchange exploitation (2021)

Facts: four chained zero-days (SSRF, deserialisation, two file-write flaws) in on-premises Exchange; web shells for persistence; LSASS dumping with ProcDump, 7-Zip archives for exfiltration, PowerShell reverse shells; Exchange Online unaffected; CISA saw DearCry ransomware used on compromised servers; attribution of the initial campaign to HAFNIUM and PRC MSS affiliation.

- Initial access category: exploitation of internet-facing server software.
- Boundaries: unauthenticated network request to SYSTEM on a mail server, which holds high privilege in the domain.
- Execution: web shells, ProcDump on LSASS, archive tools, PowerShell reverse shell.
- Endpoint opportunities: `w3wp.exe` or Exchange worker processes spawning command interpreters; new web-accessible script files; LSASS handle opens by non-system tools; archive creation of mailbox data; PowerShell network sockets.
- Blind spots: zero-day exploit traffic is encrypted web traffic, and server-side agents may be excluded for performance on mail servers; exclusions are an evasion path.
- Addressability: Direct for post-exploitation behaviours on a covered host; patching decides the rest.
- Requirements: TIR-06, TIR-07, TIR-10, TIR-12, TIR-13. Detections DET-007, DET-009, DET-010.

### INC-008 Log4Shell (2021-22)

Facts: CVE-2021-44228 affects Log4j 2.0-beta9 to 2.14.1; the CISA/CGCYBER advisory describes compromise of unpatched VMware Horizon servers, a loader masquerading as Sysinternals tools, a scheduled task running hourly, RDP movement to production hosts including security management and the disaster-recovery network, and over 130 GB sent to external infrastructure from a security management server.

- Initial access category: remote code execution in a public-facing application via a library.
- Weakness: unknown inventory of where Log4j was present; unpatched appliances.
- Endpoint opportunities: a Java service spawning a shell or downloading binaries; a binary pretending to be a Sysinternals tool but at the wrong path or unsigned; a scheduled task created by a service account; unusual RDP from a server to production hosts; large outbound transfers from security tooling servers.
- Blind spots: in the fetched advisory the investigators could not determine how some privileges and credentials were obtained, so some stages are unobserved.
- Addressability: Partial. Vulnerability and software inventory (which components exist and at what version) is a direct MATTER capability; patching is not.
- Requirements: TIR-04, TIR-07, TIR-08, TIR-10, TIR-23. Detections DET-008, DET-009, DET-010, DET-016.

### INC-009 Colonial Pipeline (2021)

Facts: DarkSide ransomware deployed on the IT network; CISA and the FBI reported no indication of lateral movement to operational technology; the company shut the pipeline as a precaution; the CEO testified that the entry point was believed to be a legacy VPN profile using single-factor authentication, and the source of the credentials was still under investigation at that time; 75 bitcoin paid, 63.7 recovered by the DOJ (reported).

- Initial access category: valid accounts on remote access (suspected; the sources hedge).
- Weakness: a forgotten legacy access path without MFA.
- Impact driver: the shutdown decision was operational, caused by uncertainty over the scope of IT compromise and the dependence of billing on IT. Technical containment of OT was not the limiting factor.
- Endpoint lesson: even if endpoint detection works, the business may not trust that it can scope the compromise. Fast, evidence-based scoping information (which hosts are affected, which are not) has operational value.
- Addressability: Partial. Cannot stop credentials being valid.
- Requirements: TIR-01, TIR-18, TIR-19. Detections DET-001, DET-006.

### INC-010 Kaseya VSA (2021)

Facts: exploitation of VSA servers via authentication bypass, arbitrary file upload and SQL injection (CVE-2021-30116 per ACSC); the VSA agent procedure decoded `agent.crt` with `certutil`, dropped a legitimate Defender executable and a malicious `mpsvc.dll` for sideloading, and ran commands that disabled Defender protections first; around 30 MSPs and well over 1,000 businesses encrypted; REvil affiliate assessed responsible by Huntress.

- Initial access category: vendor management software compromise, then trusted remote management channel.
- Weakness: internet-exposed management plane of a product with SYSTEM privileges on thousands of endpoints.
- Boundaries: the RMM agent already runs as SYSTEM, so no privilege escalation is needed.
- Endpoint opportunities: this is the clearest endpoint-detectable case in the set. Trusted management agent spawning `certutil -decode`, Defender settings changed immediately before executing a new binary, a signed Microsoft binary in the wrong directory loading an unsigned DLL beside it, then mass encryption.
- Blind spots: exclusions granted to the RMM tool; policy that trusts the RMM parent process; defence disabling that happens before MATTER can act if MATTER lacks tamper protection.
- Addressability: Direct on managed endpoints. Not addressable: the vendor's server compromise.
- Requirements: TIR-01, TIR-07, TIR-08, TIR-11, TIR-13, TIR-14. Detections DET-001, DET-011, DET-012, DET-013.

### INC-011 3CX (2023)

Facts: Mandiant found the compromise began with a trojanised X_TRADER installer, itself the product of an earlier supply chain compromise, downloaded by a 3CX employee in 2022; X_TRADER was discontinued but still downloadable; signed with a certificate in the vendor's name; DLL sideloading, in-memory loaders, reverse proxy for lateral movement, build servers on Windows and macOS compromised; suspected North Korean nexus (Mandiant: UNC4736).

- Initial access category: software from a legitimate vendor site (cascading supply chain).
- Weakness: unmaintained software remained available and trusted; signed binary is not proof of integrity.
- Endpoint opportunities: a signed installer that drops DLLs plus a benign executable that sideloads them; in-memory loading of modules; unexpected `IKEEXT` service DLL; fast reverse proxy binary; credential harvesting on the build server.
- Blind spots: the first stage occurs on a developer or admin machine with legitimate software installation, and build-environment compromise is invisible to downstream customers' endpoints.
- Addressability: Partial.
- Requirements: TIR-07, TIR-08, TIR-09, TIR-11, TIR-23. Detections DET-007, DET-008, DET-011.

### INC-012 MGM Resorts (2023)

Facts: a cybersecurity executive familiar with the investigation said the attack began with social engineering of the IT help desk; MGM shut systems promptly, estimated about $100 million September impact to Adjusted Property EBITDAR and under $10 million in third-quarter one-time expenses; ALPHV/BlackCat ransomware reportedly used; Scattered Spider representatives claimed responsibility to TechCrunch (claim).

- Initial access category: social engineering of identity processes (help-desk password or MFA reset), reported not confirmed technically.
- Weakness: weak identity verification procedures. MGM's own filing does not detail the technical weakness.
- Endpoint role: after identity compromise, the attacker used legitimate access, then deployed ransomware. Late-stage endpoint behaviours (remote tools, hypervisor and server encryption) are addressable if agents are present on those platforms.
- Blind spots: the crucial step happened on the phone and in the identity provider. Hypervisors and appliances that cannot run an agent are a known gap.
- Addressability: Integration for the entry; Partial for the ransomware stage.
- Requirements: TIR-16, TIR-17, TIR-01, TIR-19. Detections DET-001, DET-006, DET-015.

### INC-013 Caesars Entertainment (2023)

Facts: Caesars said the breach followed social engineering of an outside IT support vendor; unauthorised access 18 August, data theft 23 August, discovery 7 September; loyalty database including driver's licence and Social Security numbers taken; press reported (not confirmed by Caesars) that it paid about half of a $30 million demand; Scattered Spider representative denied involvement while press reported the group as suspected.

- Initial access category: third-party support vendor compromised through social engineering.
- Endpoint role: effectively none for the initial step. Data-theft staging may be visible on servers that hold data, if covered.
- Addressability: Outside / Integration.
- Lesson for MATTER: do not market an endpoint agent as a defence against this class. The correct product behaviour is to say so.
- Requirements: TIR-16, TIR-17 (scope statement). No endpoint detection is claimed.

### INC-014 Volt Typhoon (2023 to 2024)

Facts: US and allied agencies assess PRC state-sponsored pre-positioning in critical-infrastructure IT networks, with access maintained for at least five years in some environments; initial access through unpatched edge appliances (for example a FortiGate firewall via CVE-2022-42475); valid credentials; copying `NTDS.dit` and the SYSTEM hive using Volume Shadow Copy, `wmic` and `ntdsutil`; `netsh portproxy`; Earthworm and a custom FRP client; clearing event logs; routing through compromised SOHO devices; CISA recommends process-creation auditing, command-line logging and monitoring log clearing (Event ID 1102).

- Initial access category: edge network appliances, then valid accounts.
- Weakness: unpatched and end-of-life edge devices; weak logging; stored credentials on appliances.
- Execution and persistence: living off the land, valid credentials; deliberately few implants.
- Endpoint opportunities: individually weak but correlatable signals: `ntdsutil` and `vssadmin` on a domain controller, `netsh interface portproxy` changes, PowerShell reading security logs for logon events, log clearing, odd RDP from domain controllers. A signature-only product finds nothing; a behavioural baseline plus correlation can.
- Blind spots: network appliances run no agent; attackers use valid administrator credentials from plausible places; high false-positive risk if rules are naive, because administrators use these tools legitimately.
- Addressability: Partial. This is the strongest argument for correlation over single-event alerts and for honest limits.
- Requirements: TIR-06, TIR-07, TIR-09, TIR-13, TIR-14. Detections DET-007, DET-008, DET-014, DET-017.

### INC-015 Salt Typhoon (2025 advisory)

Facts: the joint advisory (US, Australia, Canada, New Zealand, UK and others) describes PRC state-sponsored activity since at least 2021 against telecommunications, government, transport, lodging and military networks; exploitation of publicly known vulnerabilities on exposed network-edge devices rather than zero-days (as observed); persistent firmware and configuration changes on routers; modification of TACACS+ settings; traffic mirroring and GRE/IPsec tunnels; use of Cisco Guest Shell containers; collection of subscriber and customer data.

- Initial access category: network edge devices and routers.
- Endpoint role: little. The primary targets run network operating systems, not Windows.
- Where an endpoint matters: administrator workstations and jump hosts that hold device credentials and SSH keys; a Windows endpoint may reveal credential theft on those hosts.
- Addressability: Outside for the core campaign. Do not claim otherwise.
- Requirements: TIR-06 for admin workstations only, TIR-23 for exposure reporting (software inventory on admin hosts), plus a documented out-of-scope statement.

### INC-016 CrowdStrike Channel File 291 (July 2024)

Facts (vendor's own root-cause analysis): a Rapid Response Content update released at 04:09 UTC on 19 July 2024 and reverted at 05:27 UTC caused Windows hosts running sensor 7.11 or later to crash; the template type defined 21 inputs while the sensor supplied 20; the Content Validator did not detect it and the interpreter lacked a runtime bounds check, causing an out-of-bounds read in the kernel-mode sensor driver; remediation added compile-time validation, runtime bounds checks, additional tests, staged deployment, canary testing, customer control over timing and independent reviews. Not an attack.

- Category: operational resilience, not adversary action.
- Direct design lessons for MATTER: content that is parsed by privileged code is an attack surface and a safety risk; every content update needs schema and bounds validation at build and at runtime; staged rollout with automatic rollback; a content update must never be able to prevent boot; the privileged service must fail safe (degrade and report) on bad content rather than crash; keep parsing out of the kernel entirely (consistent with ADR-0005 no custom kernel driver); a protected local last-known-good content store works offline.
- Addressability: Direct, as a requirement on MATTER itself.
- Requirements: TIR-14, TIR-15, TIR-22. Detections: not applicable; see SECURITY-VALIDATION.md for content-update fault-injection tests.

### INC-017 Salesloft / Drift (2025)

Facts: Google Threat Intelligence Group tracks UNC6395; OAuth and refresh tokens for the Drift integration were stolen and used to export data from many Salesforce instances from about 8 August 2025; the actor searched exfiltrated data for secrets such as AWS keys and passwords; later reporting extended impact to Drift Email integration tokens; Salesloft and Salesforce revoked tokens on 20 August; Google stated the incident was not caused by a vulnerability in the core Salesforce platform; ShinyHunters statements about involvement conflicted and Google had no compelling evidence connecting them.

- Initial access category: third-party SaaS supplier compromise yielding OAuth tokens.
- Endpoint role: none for the token abuse. Tokens are used from attacker infrastructure against cloud APIs.
- What a local product can contribute: reporting installed integrations or browser extensions is not the same thing; the real controls are token scoping, IP restrictions, short token lifetimes and SaaS audit log review.
- Secondary lesson: secrets stored in support tickets and CRM notes became the pivot. A local secret-exposure audit (IDP-005 / IDP-009 in the catalogue) is only loosely related and must not be presented as a defence.
- Addressability: Outside, with Integration possible only if MATTER one day ingests SaaS audit logs. That would need its own architectural decision and threat model.
- Requirements: TIR-16 (scope statement).

### INC-018 Jaguar Land Rover (2025)

Facts: JLR shut systems in early September 2025 to contain a cyber incident; global manufacturing, including three UK plants, halted for about five to six weeks depending on the source; JLR reported £196 million of cyber-related costs in Q2; the Cyber Monitoring Centre estimate of £1.9 billion and about 5,000 affected businesses is an estimate by that body, not a company figure; Reuters reported no evidence of customer data theft. Initial access, weakness and attribution are not established in the fetched sources.

- Lesson: the biggest consequence was a precautionary shutdown of a tightly coupled IT/OT supply chain, not a measured technical effect.
- Endpoint role: not assessable. Do not infer a technical cause.
- Product lesson: operators need rapid scoping and a safe, evidence-supported route back to production; recovery tooling and isolation have value.
- Requirements: TIR-18, TIR-19.

### INC-019 Collins Aerospace MUSE (2025)

Facts: RTX said ransomware was found on systems supporting MUSE; the airport systems operate outside the RTX enterprise network on customer-specific networks; airports including Heathrow, Brussels, Berlin and Dublin reportedly affected; ENISA confirmed a third-party ransomware incident; systems reportedly became reinfected after cleanup attempts (SecurityWeek); the family was reported as HardBit by two sources and as possibly Loki by another, neither verified by the reporting outlet; the UK NCA arrested an unnamed suspect.

- Initial access category: not disclosed.
- Lesson: shared third-party software that sits between many airlines and airports concentrates risk; manual fallback procedures determined the outcome.
- Endpoint role: partial. Reinfection after cleanup points to incomplete remediation: persistence not found. Evidence preservation, complete persistence enumeration and remediation plans that verify after cleanup are directly relevant.
- Requirements: TIR-01, TIR-08, TIR-18, TIR-19.

### INC-020 to INC-022 Australian incidents (December 2026)

These three incidents were live on the date of research. Only facts the organisations themselves have stated, or credible outlets reported, are recorded in the evidence files.

- Woolworths: disclosed on 4 December 2026 that cybercriminals accessed its customer database (about 14 million customer and member records); further unauthorised activity on additional systems identified on 8 December; online business shut; a dark-web seller advertised data described as 10.3 million customers (attacker claim, unverified at the time). Entry method and cause are not established.
- Australia Post: identified on 4 December 2026; says customer data (names, addresses, email addresses) and team-member data were involved; ABC reported 5 million customers and 335,000 current and former staff; no operational impact was reported. Entry method is not established.
- Megaport: 20 servers accessed and five compromised at its Latitude.sh subsidiary, the company says; core network infrastructure is reported as separate and unaffected; credentials and authentication keys reset; some customers reported crypto losses (reports, not confirmed by Megaport).

Provisional analysis (labelled as such): none of the public statements describes an endpoint-specific mechanism. Lessons already supported by the statements are about segmentation between a subsidiary's compute platform and the core network, the value of being able to reset keys quickly, and the operational cost of shutting online services while scope is unknown. These should be re-assessed when investigators publish findings. No MATTER requirement is created from them yet beyond TIR-18 and TIR-19.

## 5. Cross-incident patterns

1. Valid credentials beat exploits. Change Healthcare, Snowflake, Colonial, MGM, Caesars, Volt Typhoon and Salesloft all turned on credentials, tokens or identity processes. An endpoint can see credential theft on the host (infostealers, LSASS access, NTDS copying) but not misuse of a stolen password elsewhere.
2. Trusted software is an attack path. SolarWinds, NotPetya, Kaseya, 3CX and MOVEit show that signature and vendor-trust checks fail when the vendor is the victim. Behaviour of trusted processes must be assessed, not their provenance alone.
3. Living off the land defeats single-event alerts. Volt Typhoon and Kaseya use legitimate binaries (`certutil`, `ntdsutil`, `netsh`, `wmic`, `rundll32`). Detection needs context and correlation, with careful false-positive handling.
4. Recovery and defence tampering is a common precursor of encryption. This is a design assumption: among the fetched sources only Kaseya documents defence disabling immediately before encryption, and shadow-copy deletion is not stated in them.
5. Dwell time is a detection window. Change Healthcare shows nine days between access and encryption; Volt Typhoon shows years.
6. Worm behaviour is distinctive on the wire and on the host. WannaCry and NotPetya differ in payload but share scanning fan-out and remote execution patterns.
7. The security product is itself a single point of failure. CrowdStrike shows that content handling and rollout design can cause the outage.
8. Many large impacts come from precautionary shutdowns. Colonial, JLR, MGM and Woolworths each shut systems while scope was unknown. Fast, evidence-based scoping has value even when prevention failed.

## 6. What an endpoint product cannot do

Not addressable by MATTER, and MATTER must not claim otherwise: MFA enforcement on remote portals and SaaS tenants, help-desk verification procedures, SaaS and OAuth supplier compromise (INC-017), router and network-device compromise (INC-015), vendor build-environment compromise as such (INC-003, INC-011 first stages), cloud identity-provider trust abuse, and manual business continuity. MATTER can report host findings related to these (for example credential-stealing malware on an admin workstation) and can export evidence to systems that do address them.

## 7. Requirements derived

Cross-incident requirements TIR-01 to TIR-23 are defined in [THREAT-MODEL.md](THREAT-MODEL.md), mapped to existing feature-catalogue IDs where one exists, and to planned detections in [DETECTION-COVERAGE.md](DETECTION-COVERAGE.md). Where no catalogue feature covers a requirement the gap is stated, and no feature is added by this document. New features need their own proposal with a threat model, scope, measurable value and test strategy.

## 8. Known weaknesses of this catalogue

- Extraction was machine-assisted and not double-checked line by line.
- Several incident analyses rely on one or two sources. Sources are listed per evidence file so reviewers can judge strength.
- The "Impact" figures come from different bodies with different methods (company filings, regulators, estimators, press). Do not add them together or compare them as like for like.
- Some well-known behaviours (for example shadow-copy deletion by ransomware) are widely documented but were not stated in the specific fetched pages; where used as design input they are marked as design assumptions in DETECTION-COVERAGE.md.
- December 2026 incidents are incomplete by nature.

## 9. Maintenance

1. Intake: any maintainer can open an issue "Threat research: <incident>" when a major incident is published by a government agency or a major vendor.
2. Triage within one release cycle: relevant, not relevant (with reason) or watch.
3. For relevant incidents add an evidence file and an analysis section, then update THREAT-MODEL.md requirements and DETECTION-COVERAGE.md.
4. Re-review live incidents (currently INC-020 to INC-022) when the organisations or regulators publish findings, and at least quarterly.
5. Re-verify ATT&CK identifiers whenever the pinned ATT&CK version changes.
6. Do not add a feature because a competitor has it. A feature needs: a threat it addresses, defined scope, a measurable value, a test strategy, and an owner.
