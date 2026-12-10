# ADR-0031: Alert delivery sink abstraction and outbox

- Status: Proposed (design only; nothing implemented)
- Date: 2026-12-09

## Context

Alerts must reach the user without letting any delivery path lose, alter or block them, and without breaking the no-default-outbound rule (ADR-0013).

## Decision

1. Persist first. Delivery work is written to a `delivery_outbox` in the same transaction as the alert; a dispatcher delivers after commit with at-least-once semantics and idempotent `delivery_id`.
2. `IAlertSink` receives a read-only projection limited by a declared data class (Minimal, Local, Full), has a timeout and single concurrency, and cannot reach the writer.
3. Sinks are compiled in; no plugin loading in this milestone.
4. M6 scope: local storage (the record, not a sink), in-process cursor-based subscriptions, the IPC contract and test host. Notification sinks and the Windows pipe follow, in the UI session and service respectively. Remote delivery is out of scope and needs its own ADR, dependency review and privacy review. It must live in a separate assembly, be disabled by default, require administrator configuration, authenticate, sign payloads, audit each outcome and be revocable.
5. Failure never changes alert state. Retries use capped exponential backoff with jitter and a circuit breaker; exhausted deliveries become visible dead letters.
6. Push is a hint; the cursor read is authoritative.

## Alternatives considered

Invoking sinks inside the write transaction (a slow sink would hold the writer and a failure would roll back the alert). Fire-and-forget callbacks (silent loss). A message broker (new dependency and network surface).

## Consequences

Duplicate deliveries are possible and receivers must tolerate them. Notifications are spoofable, so they carry no evidence text and no state-changing action.
