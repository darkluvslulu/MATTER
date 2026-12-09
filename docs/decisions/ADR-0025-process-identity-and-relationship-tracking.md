# ADR-0025: Process identity and relationship tracking

- Status: Proposed (implemented on a branch; awaiting review)
- Date: 2026-12-09

## Context

Detection logic needs a reliable answer to which process an event is about and how processes relate. Windows reuses process ids, parents can exit before children, events arrive late or twice, and the reported parent is not always the creator. The telemetry layer (ADR-0023) deliberately contains no such knowledge.

## Decision

1. Add `Matter.ProcessIntelligence`, a platform-neutral library depending only on Contracts, Core and Telemetry. Telemetry does not depend on it.
2. Identity is process id plus start time. The engine keys entries by identity and keeps a separate id-to-newest-identity index.
3. A parent link is made only when the id holder started no later than the child and was not known to have exited before it. A holder that started later means the id was reused and is recorded as `PidReused`. Unmatched parents are recorded as `NotObserved` and may be linked later from a bounded waiting list.
4. The engine tolerates duplicate, late and out-of-order events: idempotent application, a bounded exit-before-start list, and inferred exits when an id is taken by a later process. A real exit report replaces an inferred one.
5. The reported parent is stored as reported. Whether it is the creator is not asserted (parent-id spoofing is documented).
6. The process table is bounded in every dimension and every drop is counted. Exited history is kept for a limited time and count so short-lived children can still be resolved.
7. The engine is fed from the sink position, after storage accepts the batch, so the in-memory view never runs ahead of durable storage. The engine reads and records; it has no ability to act on a process.
8. The snapshot collector gains an `EmitBaseline` option so already-running processes (the likely parents) are known. Events beyond the per-poll cap are now deferred to the next poll instead of lost (this fixed a silent loss in the Milestone 3 collector).
9. Extend the closed payload set additively with `process.enriched` and add the `ProcessEnrichment` telemetry source. `ProcessStartedPayload` gains `IsBaseline`. The event schema version remains 1 because the changes are additive and old events remain valid; an older reader rejects a new discriminator rather than misreading it.

## Consequences

- Relationship facts survive id reuse and out-of-order delivery, with tests.
- Short-lived processes between polls are still missed, and exit times are observation times. Better creation data needs ETW or event 4688.
- The in-memory table is not rebuilt from storage on restart; that is deferred.
- Anything consuming `ProcessView` must treat `NotObserved` and `PidReused` as unknown ancestry, not as safe.

## Alternatives considered

Keying by process id with start time as a validity check (easy to get wrong); building the table inside the telemetry pipeline (couples collection to analysis); storing the tree only in SQLite (slower, and unbounded growth is harder to control); trusting the parent id without a start-time check (wrong after id reuse).
