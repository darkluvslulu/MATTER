# ADR-0001: Process model and project layout

- Status: Accepted
- Date: 2026-12-09

## Context

MATTER needs protection that survives UI closure, privilege separation, and testable components, without microservice sprawl.

## Decision

Ship as a modular monolith per process: three processes. `Matter.Service` (privileged Windows service, SYSTEM or a dedicated virtual service account) owns sensors that require privilege, detection, policy, storage and response. `Matter.Agent` (unprivileged, per-user) performs user-context tasks and brokers notifications. `Matter.Desktop` (Avalonia) is a pure client. Risky parsers (YARA, archive, PE) run in short-lived restricted worker processes launched by the service. Library projects are created only when they contain code and tests; the provisional names in the brief (Telemetry, Protection, Detection, FileIntelligence, NetworkIntelligence, ThreatIntelligence, Response, Storage, Policy, Diagnostics) remain reserved, but Telemetry is merged into Matter.Contracts plus the service pipeline, and Protection is merged into Matter.Service until a boundary justifies a separate assembly.

## Alternatives considered

Single process with UI (rejected: UI crash or compromise ends protection); many microservices (rejected: IPC attack surface, operational cost); creating all projects upfront (rejected: empty projects imply capability that does not exist).

## Consequences and risks

Fewer assemblies initially; boundaries enforced by code review and an architecture test added with the first cross-assembly dependency. Revisit when Matter.Service exceeds a maintainable size.
