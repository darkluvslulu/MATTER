# ADR-0003: ETW as the primary user-mode sensor

- Status: Accepted (implementation pending)
- Date: 2026-12-09

## Context

Process, file, registry, network and DNS visibility is needed without a custom kernel driver.

## Decision

Use Event Tracing for Windows through Microsoft.Diagnostics.Tracing.TraceEvent, consumed in Matter.Service. Candidate providers: Microsoft-Windows-Kernel-Process, Kernel-File, Kernel-Registry, Kernel-Network, TCPIP, DNS-Client, PowerShell and WMI-Activity. Each sensor reports lost-event counts and sequence gaps (EDR-011). Provider names and field layouts must be verified on the target Windows 11 build during the first sensor spike, before any feature is moved beyond Researching. The ETW Threat-Intelligence provider is excluded from the plan: it is restricted to protected antimalware processes and is not assumed available.

## Alternatives considered

Windows Event Log only (too coarse); WMI event subscriptions (slow, limited); minifilter/kernel callbacks (see ADR-0005); Sysmon dependency (external dependency and licence terms; may be supported as an optional input later).

## Consequences and risks

ETW sessions can be stopped or tampered with by an administrator; the service monitors session health. ETW offers observation, not prevention. Event delivery is lossy under load, so loss must be measured and surfaced.
