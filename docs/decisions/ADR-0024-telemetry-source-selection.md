# ADR-0024: First telemetry sources and the Windows Event Log dependency

- Status: Proposed (implemented on a branch; awaiting review)
- Date: 2026-12-09

## Context

The telemetry foundation needs real sources to prove the design, but not every source is available on every system, several need privilege or audit policy MATTER must not change silently, and ETW needs its own spike (ADR-0003). The full evaluation is in `docs/TELEMETRY_SOURCES.md`.

## Decision

1. Implement three source types, chosen because each can be tested and none needs a driver or a policy change:
   - process snapshot diff, with identity and ancestry (portable and Toolhelp enumerators);
   - Windows Event Log polling, reading only listed event ids from listed channels, with a record-id checkpoint;
   - process and log gaps reported as data.
2. Event log mapping is a pure function over a plain record (channel, provider, id, record id, time, named data fields). Fields are read by name. A recognised event with a missing required field is reported as an unreadable record, not guessed. Provider and channel must both match, so a look-alike log cannot inject a mapped event.
3. The event XML is untrusted: DTD processing is prohibited, no resolver is used, and document size, field count and value size are bounded.
4. Data minimisation: scheduled task definitions become a hash and a length; logons keep a SID and logon type only; command lines are not collected.
5. Add one production dependency: `System.Diagnostics.EventLog` 10.0.0 (MIT, Microsoft, part of the .NET platform), referenced only by `Matter.Telemetry.Windows`. Alternatives considered: P/Invoke to `wevtapi.dll` directly (more unsafe code to maintain and review), WMI event queries (heavier and slower), Sysmon (third-party agent, not acceptable as a dependency). Licence is on the allow-list. `NuGetAudit` reports no known vulnerabilities at the time of writing; re-check at merge.
6. `Matter.Telemetry.Windows` enables `AllowUnsafeBlocks` and `DisableRuntimeMarshalling`, which the `LibraryImport` source generator requires for the Toolhelp structure. These settings apply to that project only.
7. Defer ETW (including the TraceEvent dependency), file, registry and network telemetry, event 4688 collection, and privilege-use events. Reasons are in the source matrix. Each needs its own ADR and spike.
8. MATTER does not elevate privilege, enable audit policy, or modify any log setting to obtain a source. An unreadable channel is reported through the capability probe and as a `SourceUnavailable` gap.

## Consequences

- With default Windows settings the Security-log events may simply not exist. The telemetry will show that as unavailable or silent; downstream logic must treat silence as unknown.
- The Toolhelp and event log code could not be run during development. Windows CI is the first execution; until it passes, those parts are not verified.

## Alternatives considered

Starting with ETW (richer data, higher risk and a larger dependency, unproven here); polling `Win32_Process` through WMI (slow and a wider attack surface); reading event log files directly (bypasses the supported API and its access control).
