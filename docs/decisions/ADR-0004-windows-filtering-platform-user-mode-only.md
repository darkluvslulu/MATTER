# ADR-0004: Windows Filtering Platform: user-mode only

- Status: Accepted
- Date: 2026-12-09

## Context

Network blocking and isolation need a supported enforcement path.

## Decision

Use WFP user-mode management APIs (Fwpm*) to add MATTER-owned provider, sublayer and filters. No callout driver. Every blocking filter has an owner tag, can be enumerated, and isolation filters carry an automatic release timer unless confirmed (NET-003, NET-010). Windows Firewall rule auditing uses the INetFwPolicy2 COM interface read-only.

## Alternatives considered

Callout driver (kernel risk, ADR-0005); packet-capture based blocking (not enforcement); third-party filter libraries (new dependencies without benefit over the native API).

## Consequences and risks

Filtering by address, port, application and user is possible; deep payload inspection is not. The service must clean up filters on uninstall and recover them after crashes.
