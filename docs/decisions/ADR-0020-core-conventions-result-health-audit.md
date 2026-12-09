# ADR-0020: Core conventions: Result, health, audit, time

- Status: Accepted
- Date: 2026-12-09

## Context

Components need one consistent way to report expected failures, health and privileged actions, and every one of those paths must fail closed. The brief requires explicit error handling, health-check contracts and audit-event contracts before any engine is built.

## Decision

1. Expected failures are returned, not thrown: `Matter.Core.Result` and `Result<T>` carry an `OperationError` (stable machine code plus message). A default (uninitialised) result is a failure, never a success. Exceptions remain for programming errors and unrecoverable states. The error type is named `OperationError` because `Error` collides with a reserved language keyword (analyser CA1716), and generic factories live on the static `Result` class (CA1000).
2. Time uses the built-in `System.TimeProvider`; no custom clock abstraction is introduced. Tests supply a fake provider. Wall-clock time is never the sole ordering mechanism (sequence numbers are).
3. Health: `Matter.Contracts` defines `HealthState`, `HealthReport` and `IHealthCheck`. `Unknown` is the zero value and is not healthy. `Matter.Diagnostics.HealthAggregator` runs checks concurrently with a per-check timeout and combines them fail-closed: throwing, timing out, null, malformed or mislabelled reports become Unhealthy; an empty check set is Unknown; the overall state is the most severe (Healthy < Unknown < Degraded < Unhealthy). Exception messages are not copied into reports because they may contain sensitive data; only the exception type is recorded. Caller cancellation propagates rather than being reported as health.
4. Audit: `AuditRecord` and `AuditRecordValidator` define the schema for privileged decisions, including denied attempts. The actor is supplied by the service from the authenticated connection. Denied and failed outcomes require a reason. Persistence and hash-chaining arrive with `Matter.Storage` (WP3).
5. Shared validation primitives are internal to `Matter.Contracts` (`ValidationRules`) so all contracts apply identical rules. Patterns end in `\z` because `$` accepts a trailing newline (a defect found by the first test run).
6. Dependency direction: `Matter.Contracts` and `Matter.Core` depend on nothing; `Matter.Diagnostics` depends on `Matter.Contracts` only. Health aggregation was placed in Diagnostics rather than Core so Core stays dependency-free.

## Alternatives considered

Exceptions for all failures (hides failure paths from callers); a third-party Result library (dependency for about 100 lines); a custom `IClock` (duplicates `TimeProvider`); Microsoft.Extensions.Diagnostics.HealthChecks (brings ASP.NET-style hosting concepts and a larger dependency tree into a security service, and does not provide fail-closed Unknown semantics); placing the aggregator in Core (Core would depend on Contracts).

## Consequences and risks

Logging, dependency injection and configuration conventions (Microsoft.Extensions.*) are not yet decided: they need a dependency review and arrive with the service host (WP6). `HealthReport.Reason` is free text; callers must not place secrets in it. Public API stability is not yet enforced; a public API analyser should be evaluated before the first release.
