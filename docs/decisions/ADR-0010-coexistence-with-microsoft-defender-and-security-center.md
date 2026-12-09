# ADR-0010: Coexistence with Microsoft Defender and Security Center

- Status: Accepted
- Date: 2026-12-09

## Context

Users will install MATTER on machines that rely on Defender.

## Decision

MATTER does not register as the antivirus provider and does not disable, modify or interfere with Microsoft Defender. Registration with Windows Security Center is gated: Microsoft documents the Microsoft Virus Initiative (MVI) criteria, including real-time protection, independent lab certification and signing requirements, and the newer Windows endpoint security platform currently requires MVI membership. MATTER therefore positions itself as complementary telemetry, detection and response, and the UI states plainly that Defender remains the registered real-time protection provider.

## Alternatives considered

Impersonating registration through undocumented APIs (rejected: unsafe, deceptive and abused by malware).

## Consequences and risks

If MVI is pursued later, it requires drivers, ELAM and testing, which contradicts ADR-0005 and needs a new decision.
