# Attack scenarios for validation

Status: proposed, awaiting review. First edition 2026-12-09. **No scenario has been built or executed.**

Each scenario is a benign simulation of a behaviour class from [THREAT-RESEARCH.md](THREAT-RESEARCH.md), not a replica of any malware. Scenarios are run only under the rules in [SECURITY-VALIDATION.md](SECURITY-VALIDATION.md). Detection IDs refer to [DETECTION-COVERAGE.md](DETECTION-COVERAGE.md). Where a scenario depends on a framework (for example Atomic Red Team or MITRE Caldera), use is subject to licence and safety review before adoption; none has been reviewed yet.

## Method tiers

1. Unit tests on synthetic event streams (safe on any developer machine).
2. Replay of recorded or generated telemetry files against detection logic (safe anywhere).
3. Benign simulators running in the isolated lab: custom harmless programs that create the behaviour (file rewriting on a lab-created directory, creating a test service that runs a no-op).
4. Reviewed emulation tooling in the lab only.

Real malware samples are never used on developer workstations, and are not required by this plan.

## Scenarios

| ID | Behaviour class | Incidents | Safe simulation | Tier | Expected result when implemented | Benign negative control | Detection |
|---|---|---|---|---|---|---|---|
| SC-01 | Mass encryption-like rewrite | INC-001,002,009,010,012,019 | Harmless tool rewrites a lab directory of generated files with random bytes, renames them with a new extension, drops one identical note in each folder | 1,2,3 | High-severity ransomware-behaviour finding, process suspended per policy, audit entries, evidence manifest | Backup tool and archive compression of same directory; installer writing many files | DET-001, DET-006 |
| SC-02 | Canary interaction | INC-001,010 | Modify and rename a lab canary file | 1,3 | Canary alert | User opens a canary read-only | DET-006 |
| SC-03 | Recovery interference | INC-001,002,010 | In a lab VM only: invoke the standard administrative commands to stop a test backup service and delete a lab-created snapshot | 3 | Recovery-tampering finding, correlated with lineage | Scheduled maintenance run by an admin tool | DET-002 |
| SC-04 | SMB fan-out | INC-001,002 | Harmless program makes short TCP connection attempts to many lab hosts on SMB ports | 2,3 | Fan-out finding naming the process | Inventory scan by an allowed tool; file-sync client | DET-004 |
| SC-05 | Remote service creation | INC-001,002,010 | Lab host A creates a no-op service on lab host B via admin share | 3 | Remote-service finding | Software deployment tool | DET-005 |
| SC-06 | Raw disk write attempt | INC-002 | Open a lab virtual disk handle (attached empty VHD) for write using a simulator | 3 | Finding on raw device write | Disk-management tool | DET-003 |
| SC-07 | Credential access | INC-002,003,005,014 | Simulator opens a handle to a lab dummy process (not LSASS on a real system) with memory-read access; separate test of file-access rules against lab-created fake hive files | 1,2,3 | Credential-access finding | Allowed security tool | DET-007, DET-014 |
| SC-08 | LOLBin chain | INC-002,003,007,010,014 | Use certutil to decode a harmless text payload then run a no-op; create a portproxy rule in a lab VM | 3 | Chain finding with parent and command line | Admin using certutil for certificates | DET-008 |
| SC-09 | Server worker spawns shell | INC-004,007,008 | Test web server in lab with a script that spawns a no-op interpreter | 3 | Finding | Legitimate CGI script | DET-009 |
| SC-10 | Staging and exfil | INC-004,005,007,008 | Create a large archive from lab files and send it to a lab sink host | 3 | Staging and transfer finding | Backup to sanctioned target | DET-010 |
| SC-11 | Trusted-process anomaly and sideload | INC-003,010,011 | Signed benign host program loads a lab-created unsigned DLL from an unexpected path | 3 | Finding | Application loading its own plug-in | DET-011 |
| SC-12 | Defender disablement | INC-010 | In lab VM, set a Defender exclusion for a lab path then run a no-op program | 3 | Finding | Admin sets exclusion for development folder | DET-012 |
| SC-13 | Log clearing | INC-014 | Clear a lab VM's test log | 3 | Finding | Scheduled log rotation | DET-014 |
| SC-14 | Credential-store read | INC-005,006 | Simulator reads lab-created fake credential-store files, then connects to lab sink | 3 | Finding | Browser reading its own store | DET-015 |
| SC-15 | Exposure audit | INC-001,007,008 | Lab VM with SMBv1 enabled and one with it off | 3 | Audit differentiates the two | n/a | DET-016 |
| SC-16 | Content-update fault injection | INC-016 | Feed MATTER a malformed, truncated, oversized and wrongly versioned content bundle in the lab | 1,3 | Rejected safely, last-known-good retained, host still boots and runs | Valid bundle accepted | TIR-15 |
| SC-17 | MATTER tamper attempts | INC-010,014,016 | Attempt to stop service, edit config, send malformed or replayed IPC message, truncate audit database, replace binary with older version | 1,3 | Each refused or detected; health becomes Degraded visibly; audit verification reports break | n/a | TIR-14, TIR-22 |
| SC-18 | Telemetry flood | design | Generate events at a rate above capacity | 1,3 | Bounded memory, drop counters, no crash | Normal load | TIR-21 |
| SC-19 | Isolation and recovery | INC-001,009 | Trigger timed host isolation in lab and restore | 3 | Network cut, MATTER path stays open, auto-release | n/a | TIR-19 |

## Scenarios that are not endpoint tests

INC-006, 012, 013, 014 (edge devices), 015, 017 and the Australian incidents are mainly identity, SaaS, supplier or network failures. They are tabletop topics only; MATTER makes no endpoint test claim for them.

## Test-data rules

All files, services, accounts and hosts are generated for the lab. Do not copy real malware, real credentials or real personal data into any test.
