# ADR-0030: Alert lifecycle state machine and actor authority

- Status: Proposed (design only; nothing implemented)
- Date: 2026-12-09

## Context

M5 has five states and arbitrary actor strings. The product needs a lifecycle that reflects human triage, forbids arbitrary mutation and attributes every change to an authenticated principal.

## Decision

1. Eight states: New, Acknowledged, Investigating, Escalated, Reopened, Resolved, Dismissed, Suppressed. M5 Open becomes New; Expired is removed; live alerts are never auto-expired.
2. The transitions are a closed table (ALERT_STATE_MACHINE.md). No API accepts a target state and writes it. Invalid pairs are rejected for every role.
3. Roles: Observer, Operator, Administrator, System. The role is derived from the authenticated channel (ADR-0015), never from message content. Authorisation is enforced in the service. System may only create alerts and reopen expired suppressions.
4. Reason codes are enumerations; required for Escalate, Resolve, Dismiss, Suppress and Reopen; notes bounded to fit the audit reason limit. High and Critical alerts require a note to be closed.
5. Suppression is a bounded, recorded state of one alert (up to 7 days Operator, 30 days Administrator). It never hides detections: occurrences continue to be counted.
6. Optimistic concurrency by expected version; idempotency by request id.
7. Resolved means a person closed the matter, not that anything was removed. No transition triggers any action on the system; response remains out of scope (ADR-0022).

## Alternatives considered

A free-form status field (rejected: arbitrary mutation). Automatic expiry (rejected: loses unreviewed alerts). Owner assignment for Investigating (deferred).

## Consequences

M5 lifecycle code and tests are replaced when M6 is built; the existing M5 transition tests inform the new suite. Same-user malware reaching the user pipe can close non-Administrator transitions; the history and required notes make that visible but do not prevent it.
