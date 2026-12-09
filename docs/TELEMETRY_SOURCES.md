# Endpoint Telemetry Sources

Status of every Windows telemetry mechanism evaluated for the telemetry foundation (Milestone 3, ADR-0023 and ADR-0024). Nothing here is a detection. The foundation collects facts with provenance and reports what it could not collect.

Important: availability differs by Windows edition, audit policy, privilege and configuration. MATTER must never assume a source exists; it probes, reports `Unavailable` or `RequiresPrivilege`, and records a gap. MATTER does not elevate privilege and does not change audit policy or registry settings to make a source appear.

Verification legend: Executed here means run by the automated tests in the Linux build environment. Windows CI means the test exists and runs on the `windows-latest` GitHub Actions runner after a push, and was not run locally. Unverified means no test exists.

## 1. Evaluation matrix

| Source | Mechanism | Needs | Loss model | Status in this milestone |
|---|---|---|---|---|
| Process start and exit (baseline) | Periodic snapshot diff. Portable enumerator uses `System.Diagnostics.Process`; Windows enumerator uses Toolhelp, `GetProcessTimes`, `QueryFullProcessImageName` | No special privilege for most processes; protected processes are omitted and counted | Short-lived processes between two snapshots are never seen | Implemented. Diff logic Executed here. Toolhelp enumerator: Windows CI. |
| Process identity and ancestry | PID plus start time as identity; parent accepted only if present in the same snapshot and started no later than the child | Same as above | Parent exited before the snapshot: ancestry unknown, not guessed | Implemented (same verification as above) |
| Service installation | Event 7045, System log, provider Service Control Manager. Fields: ServiceName, ImagePath, ServiceType, StartType, AccountName | Read access to the System log | Log wrap or clear, reported as a gap from record ids | Implemented. Mapping Executed here from sample XML. Live reading: Windows CI (reads a custom log only; real SCM events are not forged). |
| Scheduled task created, updated, deleted | Events 4698, 4699, 4702, Security log. Task definitions are reduced to SHA-256 and length | Security log read access, and the audit subcategory that produces these events (Other Object Access Events, per Microsoft Learn) | Same as above; also silent if the audit policy is off | Implemented. Mapping Executed here. Live reading unverified. |
| Authentication | Events 4624 and 4625, Security log. Keeps logon type and target SID only | Security log read access; Audit Logon policy | Same as above | Implemented for the two events. Mapping Executed here. Live reading unverified. |
| Privilege use | Events such as 4672 and 4673 | Security log; Audit Special Logon and Sensitive Privilege Use | Very high volume | Deferred. Volume and privacy need sampling and aggregation design. |
| Process creation with command line | Event 4688 | Audit Process Creation (Detailed Tracking) and the separate policy "Include command line in process creation events". The second is off by default | Silent when the policies are off | Deferred. MATTER must not change audit policy silently, and command lines can hold secrets. |
| Process, image load, thread events | ETW providers (for example Microsoft-Windows-Kernel-Process) via TraceEvent (ADR-0003) | An elevated service or membership of a performance log group; trace sessions have buffer loss that must be measured | Lost buffers and session stop | Deferred. Needs its own spike and a decision on the TraceEvent dependency. Unverified. |
| ETW Threat-Intelligence provider | Protected ETW provider | Protected Process Light and an ELAM-signed service | n/a | Excluded by ADR-0003. |
| File system activity | ETW Kernel-File, USN journal, or a minifilter | ETW or USN: privileged. Minifilter: kernel driver, excluded initially | Journal wrap; ETW buffer loss | Deferred. Unverified. |
| Registry changes | ETW Kernel-Registry or `RegNotifyChangeKeyValue` for chosen keys | Privileged for ETW | ETW buffer loss; notifications do not say what changed | Deferred. Unverified. |
| Network connection metadata | ETW Kernel-Network, WFP user-mode events (ADR-0004), `GetExtendedTcpTable` polling | Privileged for ETW and WFP | Polling misses short connections | Deferred. Unverified. |
| Windows service state changes (start, stop) | Event 7036 and service control manager notifications | System log read access | Same as 7045 | Deferred. Installation (7045) is covered; state changes are not. |
| Sysmon | Third-party driver and service | Install by the user | n/a | Not used. MATTER does not depend on, install or configure another vendor's agent. |

Milestone 4 adds a process metadata source (`process_enrichment`: hash, signature, token context) and an `EmitBaseline` option for the process snapshot source. See `docs/PROCESS_INTELLIGENCE.md`.

## 2. Privacy and minimisation

- Never collected by default: file contents, command lines, environment variables, credentials, scheduled task definitions (only a hash and length), account names, workstation names, IP addresses of logons.
- Collected and potentially personal: image paths (can contain a user profile folder name), SIDs, service and task names. Image paths can be switched off with `ProcessSnapshotOptions.IncludeImagePath`.
- Retention: stored telemetry is capped (default one million rows, oldest removed first). Audit records are separate and never deleted by telemetry retention.
- Telemetry stays on the machine. There is no network egress in this milestone.

## 3. Platform and edition notes

- Home editions do not include the Local Group Policy Editor, but audit policy can still be set with command-line tools. MATTER reads the result; it does not set it.
- The Security log needs a privileged or delegated account. A non-elevated run reports `AccessDenied` through the capability probe and the supervisor records a `SourceUnavailable` gap. This was designed from Microsoft documentation and has not been tested against a real restricted account.
- A log can be cleared or can wrap. The collector compares record ids with its checkpoint at start and emits a `SourceLogReset` gap.
- Time stamps from the event log are stored as source time with `TimeBasis.Source`; process start times are `ReportedFact`; observed exits are `Observed`. Delay is only judged for `Source` time.

## 4. Known limitations of this milestone

1. Windows-specific code (Toolhelp P/Invoke and the event log reader) was compiled but not executed during development, because development ran on Linux. Its tests are Windows-only and run in CI.
2. The snapshot collector cannot see processes that start and exit between snapshots. It is a baseline, not a complete process-creation record, and must not be used as evidence that a process did not run.
3. There is no IPC and no service host in this milestone. Telemetry is not exposed to any other process, which also means no IPC attack surface was added. Running the collectors as a Windows service, and any access to stored telemetry from the desktop UI, are later work that needs the IPC design in ADR-0015.
4. There is no desktop UI project, so the requirement that collection must not depend on the UI is met by construction: the telemetry libraries reference no UI code.
5. Gap events record that loss may have happened; they cannot recover lost events.
