# Data Flow

## 1. Event path

```
Sensors (ETW, event log, file feed, network)  [Z0/Z1]
  -> per-sensor bounded buffer (BoundedEventBuffer, drop counted)
  -> validation (SecurityEventValidator)  -- invalid: rejected + counted + health event
  -> enrichment (lineage, hashes, signature status; may call workers)
  -> detection engines (rules, scoring)  -> alerts
  -> storage (hash-chained SQLite)  -> retention
  -> IPC -> Agent/Desktop (read-only views, approved commands)
```

### Telemetry foundation (implemented in Milestone 3, ADR-0023)

```
Collector (ITelemetryCollector)           emits TelemetryDraft only
  -> CollectorContext                      stamps event id, provenance, epoch, sequence (before queueing)
  -> PriorityIngestBuffer                  Low / Normal / High / Critical, bounded, never blocks, drops counted
  -> TelemetryProcessor                    validate -> duplicate filter -> reorder hold -> release with delivery notes
  -> SequenceGapTracker                    gap events (SequenceGap, QueueOverflow) at Critical priority
  -> ITelemetrySink (TelemetryStore)       atomic batch, retry, hold on failure, SinkFailure gap after recovery
```

`CollectorSupervisor` restarts failed collectors and records `CollectorRestarted` and `SourceUnavailable` gaps. Detection, enrichment and IPC are not part of this path yet.

Rules: each stage has a bounded input; overload sheds the lowest-priority events first (informational before alerts), and every shed event increments a visible counter. Sequence numbers per producer expose gaps.

## 2. File verdict path

Event -> scan queue -> hash (FI-001) -> reputation cache -> signed hash list -> Authenticode -> worker (YARA-X, parsers) -> verdict {Clean, Suspicious, Malicious, Unknown, Error}. Error and Unknown are never rendered as Clean. Verdict feeds alerts and, if policy allows, a remediation plan.

## 3. Response path

Alert -> remediation planner -> policy decides approval mode -> persisted plan and audit entry -> action executor in service -> result audit -> undo journal.

### Process intelligence (implemented in Milestone 4, ADR-0025 and ADR-0026)

Snapshot collector (with baseline) -> telemetry pipeline -> storage sink -> process intelligence sink -> process table. The table asks the enrichment collector, without blocking, for hash, signature and token context; the enrichment collector emits `process.enriched` events back into the same pipeline. Relationship context is computed on demand from the table. Nothing in this path terminates, suspends or modifies a process. Details and limits are in `docs/PROCESS_INTELLIGENCE.md`.

### Detection (implemented in Milestone 5, ADR-0027 and ADR-0028)

Telemetry pipeline -> storage sink -> process intelligence sink -> detection sink -> detection engine -> in-memory alerts. Evaluation happens only after the inner sinks succeed. Alerts are not persisted, are not sent to the response path, and state that a detection is not proof of compromise. Details and limits are in `docs/DETECTION_ENGINE.md`.

## 4. Update path

Fetch (user-enabled) -> size/shape check -> signature verification -> version check (monotonic) -> stage to temp -> validate load in a worker -> atomic swap -> retain previous -> audit. Any failure leaves the previous bundle active.

## 5. Data inventory

| Data | Location | Retention | Leaves device |
|---|---|---|---|
| Security events | Event store | Policy-bound, default capped by size and age | No |
| Verdict cache | Event store | Until rule update or TTL | No |
| Quarantined files | Vault | Until user decision; quota alert before eviction | No |
| Command lines | Event store | Subject to redaction rules | No |
| DNS queries | Event store | Short retention | No |
| Diagnostics bundle | User-chosen path | User-controlled | Only if the user sends it |
| Reputation lookups (opt-in) | n/a | n/a | Hash prefixes only, after consent |

Default outbound traffic: none (ADR-0013).
