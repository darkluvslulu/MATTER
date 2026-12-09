# ADR-0023: Endpoint telemetry foundation

- Status: Proposed (implemented on a branch; awaiting review)
- Date: 2026-12-09

## Context

Detection needs trustworthy telemetry. The threat architecture audit found that the existing buffer sheds the newest events (a flood can blind a sensor), that no event carries provenance, and that loss is not recorded as data. Telemetry also arrives duplicated, late, out of order, or not at all, and the source is treated as untrusted. This ADR defines the collection layer only. It contains no detection logic and no response actions.

## Decision

1. Collection is separate from detection. `Matter.Telemetry` has no reference to any detection code, and the event contract contains facts, never verdicts.
2. Contracts live in `Matter.Contracts`: `TelemetryEvent` (schema version 1), `TelemetryProvenance`, `ProcessIdentity` (PID plus start time) and a closed set of payload types, serialised with System.Text.Json polymorphism. Unknown payload discriminators are rejected on read. The validator rejects, never truncates or repairs.
3. Identity is stamped by the framework. A collector produces a `TelemetryDraft`; `CollectorContext` assigns the event id, provenance, collector epoch, and a per-epoch sequence number. Sequence numbers are assigned before the event is queued, so dropped events leave a gap that can be counted. A new epoch starts on every collector start, so restarts are visible.
4. Ingest is a bounded multi-producer, single-consumer buffer with a separate fixed-size queue per priority (Low, Normal, High, Critical). Producers never block. A full class drops the new event and counts it. Consumption is highest class first, so a flood of low-value events cannot displace higher classes. Gap events are Critical. This implements proposal P02 of the audit and fixes defect X-01 for the telemetry path; the old `BoundedEventBuffer` is unchanged.
5. The processor validates, drops duplicates (bounded cache keyed by the dedup key, with a time limit), holds events for a short window and releases them sorted by source time, and flags delivery: Late (older than something already released), OutOfSequence, Delayed (collected long after the source time, source-stamped events only). The hold buffer is bounded; on overflow the oldest are released early and counted.
6. Missing events are found from sequence numbers. Each (collector, epoch) stream tracks the contiguous sequence and a bounded set of numbers seen above a hole. A hole is reported after a grace period (twice the reorder window) so ordinary reordering is not reported as loss. Drops by the ingest buffer count as known loss and are reported as `QueueOverflow`; holes never seen or dropped are reported as `SequenceGap`. Counting happens when an event enters the buffer, so time spent waiting is never mistaken for loss.
7. The supervisor runs each collector in isolation, restarts failures with exponential backoff (1 s doubling to 60 s, reset after a stable run), uses a long retry (5 minutes) for sources that report themselves unavailable, and emits Critical gap events (`CollectorRestarted`, `SourceUnavailable`). It never raises privilege.
8. The pipeline writes through `ITelemetrySink`. On sink failure it retries a bounded number of times, keeps the unwritten batch, stops draining so the bounded queues fill and shed by priority, reports Unhealthy, and after recovery records the outage as a `SinkFailure` gap with the number of events dropped meanwhile. A sink that throws is treated as a failure.
9. Health is data. `TelemetryPipeline` and `CollectorSupervisor` implement `IHealthCheck` and expose counters (received, rejected, duplicates, late, out of sequence, delayed, gap events, drops per class, sink failures, maximum lag, queue depth). Degraded and Unhealthy follow ADR-0020 rules; a loss that has passed out of the recent window clears the state but never the counters.
10. Storage is `TelemetryStore` in `Matter.Storage` (migration 2): one transaction per batch, unique dedup key (so replays after a restart are ignored), a row cap with oldest-first removal, and re-validation of rows on read. Checkpoints are stored in `collector_checkpoint`. Both are separate from the append-only audit log.
11. Resource bounds: every buffer has a configured capacity (four ingest queues, hold buffer, duplicate cache, gap tracker streams and per-stream holes, row cap). Option values are validated at construction.
12. Windows-specific code is isolated in `Matter.Telemetry.Windows` (ADR-0024). `Matter.Telemetry` has no third-party dependency and runs on Linux, which is what makes it testable here.
13. The synthetic source exists only for tests. The validator rejects it unless a test configuration allows it, and no synthetic collector ships in a production assembly.

## Consequences

- A flooded sensor keeps its high-priority events and its loss is visible, but gap events are only as complete as the counters: a collector that dies and never restarts shows up in collector health, not as a gap.
- The ordering stage adds latency equal to the reorder window (default 2 s). Detection logic that needs lower latency will have to consume events earlier and accept disorder.
- Duplicate suppression is bounded. Duplicates outside the cache window pass the memory filter, and the store's unique key is the final guard.
- Sequence accounting is in memory. After a service restart, streams start fresh; the restart itself is the recorded gap.
- Events dropped while a collector holds the only copy are lost. The foundation records that, it does not prevent it.

## Not done here

IPC, service hosting, ETW, file, registry and network sources, enrichment, retention beyond a row cap, tamper evidence for telemetry, and any detection or response. See `docs/TELEMETRY_SOURCES.md`.
