# Alert delivery architecture (proposed)

Status: proposed design; not implemented. No sink, pipe, notification or remote code exists in the repository today. ADR-0031 records the decision; ADR-0015 already defines the pipe policy this design builds on.

## 1. Principles

1. Persist first. An alert is committed (with its outbox rows) before any sink sees it. A sink can fail, hang or lie without affecting the stored alert.
2. Local-first, no default outbound. Out of the box the only enabled outputs are the local database and in-process subscribers. No network sink exists unless an administrator configures it, and then it is authenticated, audited and revocable (ADR-0013).
3. Delivery is a hint, not the record. A notification or push can be lost; the database list and cursor are authoritative.
4. A sink receives a read-only projection and cannot call the writer or change state.
5. At-least-once delivery with idempotent receivers. Duplicates are expected and identified by `delivery_id`.

## 2. Abstraction

```
interface IAlertSink                      (in Matter.Alerts; no SQLite, no network types)
    SinkDescriptor Descriptor { id, kind, data class, trust class, max payload bytes, timeout, concurrency=1 }
    ValueTask<DeliveryResult> DeliverAsync(AlertDelivery delivery, CancellationToken ct)

record AlertDelivery   { delivery_id, alert_id, alert_version, sequence, projection: AlertView, attempt, created_utc }
record DeliveryResult  { Outcome: Delivered | Retry(after) | Failed(permanent) | Rejected(unauthorised), ErrorCode (enumeration), Detail (bounded text) }
```

Data classes limit what the projection contains:

| Class | Fields |
|---|---|
| Minimal | alert id, sequence, rule title (with the experimental label), severity, confidence, state, time |
| Local | Minimal plus summary, evidence codes and descriptions, process name |
| Full | Local plus evidence facts including paths, provenance, event ids |

A sink is registered with the class it is allowed; the dispatcher builds the projection, so a sink cannot ask for more than its class. Paths and user names appear only in Local and Full, which are for local, authenticated consumers. Notification sinks are Minimal. A remote sink defaults to Minimal and each extra field needs an explicit configured opt-in.

## 3. Persistence and dispatch

```
 writer transaction ──> alert / transition / audit / delivery_outbox rows ──> COMMIT
                                                                   │
                                          dispatcher (single loop, bounded concurrency per sink)
                                                                   │
              select Pending where next_attempt_utc <= now (ordered by severity, sequence)
                                                                   │
           mark InFlight (own small tx) ─> sink.DeliverAsync (timeout, cancellation)
                                                                   │
                       Delivered ─> mark Delivered (+ audit for remote sinks)
                       Retry     ─> attempts+1, next_attempt = backoff(attempt) with jitter, capped
                       Failed or attempts exhausted ─> DeadLetter (kept, visible, alert untouched)
```

`delivery_outbox`: `delivery_id`, `alert_id`, `alert_version`, `sink_id`, `state` (Pending, InFlight, Delivered, Retrying, DeadLetter, Cancelled), `attempts`, `next_attempt_utc`, `last_error_code`, `created_utc`, `delivered_utc`, `payload_sha256`. A unique index on (alert id, alert version, sink id) makes enqueueing idempotent. At start-up `InFlight` rows return to Pending. A disabled or removed sink cancels its rows with an audit record, it does not delete them.

Backoff hypothesis: 5 s, 30 s, 2 min, 10 min, 1 h, capped at 6 attempts for notification sinks and 12 for remote sinks; values are configuration, to be validated by tests, not measurements. Per-sink circuit breaker opens after consecutive failures and probes occasionally, so a dead endpoint costs one attempt per probe interval, not one per alert.

Ordering: within a sink, by alert `sequence` and version for the same alert; there is no global ordering promise across sinks. Critical and High alerts are selected first.

Coalescing: during a burst, notification sinks receive one summary (count, highest severity) rather than a toast per alert. The individual alerts remain in the store.

## 4. Sink evaluation

| Sink | Decision | Reason | Configuration |
|---|---|---|---|
| Local persistent storage | The system of record, always on, not a sink and not disable-able | Everything else depends on it | none |
| Local event subscription (in process) | Included in M6 | Cheap, testable, needed by the UI host. Implemented as a cursor read plus a bounded push hint: a subscriber that falls behind loses hints, not alerts, and resynchronises by reading from its last sequence. | none |
| Authenticated local IPC | Contract and test host in M6; Windows named pipe transport after (ADR-0015) | The path a UI or CLI will use to list alerts and request transitions | built in; roles from OS identity |
| Desktop notification | Designed; implemented after IPC, in the UI session only | A service in session 0 cannot show UI; toasts are a hint only and can be spoofed (section 7) | on by default for High and Critical once a UI exists, user can turn off; Minimal class |
| Future remote delivery | Not in M6. Separate assembly and ADR when approved. | It is outbound traffic from a security product; needs dependency, TLS, credential and privacy review | disabled; administrator only |

### 4.1 Local subscription

`Subscribe(cursor)` returns alerts with `sequence > cursor` in order, then new ones as hints. Subscribers are bounded (channel capacity per subscriber; overflow drops hints and sets a flag telling the subscriber to re-read). A subscriber cannot hold up the writer or other subscribers. Every subscription is created through an authorised call; the data class is bound to the caller's role.

### 4.2 Authenticated local IPC (contract)

Transport per ADR-0015: service-created named pipe, explicit DACL, remote clients rejected, `FirstPipeInstance` to prevent pipe squatting, separate admin pipe. Client identity comes from the connection (impersonation token, process id checked against start time), never from the message.

| Command | Pipe | Role | Notes |
|---|---|---|---|
| `ListAlerts(cursor, filter, limit)` | read | Observer | page size capped (hypothesis 100) |
| `GetAlert(id)` | read | Observer | Local data class |
| `Transition(id, expected_version, request_id, to, reason...)` | user command, admin for admin-only rows | Operator or Administrator | service re-checks role and table |
| `Subscribe(cursor)` | read | Observer | hint stream |
| `GetHealth()` | read | Observer | includes integrity and delivery state |
| `ConfigureSink(...)`, `RotateSinkCredential(...)` | admin | Administrator | audited |

Messages: length-prefixed, maximum size enforced before parsing, strict schema, unknown fields rejected, request freshness (a nonce or timestamp window plus a per-connection counter), and per-client rate limits. There is deliberately no `CreateAlert`, no `SetState` and no "run action" command.

### 4.3 Desktop notification

Raised by the UI process on behalf of the signed-in user, from a subscription. Content: static template, severity, rule title (experimental label included), count. Never evidence text, paths or command lines. Plain text only, with control and bidirectional characters removed and length capped. No buttons that change state; the only action opens the alert in MATTER. Rate-limited and coalesced. Users can turn it off. It states "A detection is not proof of compromise" in the alert view, not the toast.

### 4.4 Future remote delivery (requirements, not a design to build now)

Disabled by default and impossible to enable without an administrator action on the admin pipe, audited. Required before any code: its own ADR, a dependency review, a data-flow and privacy review, and tests. Minimum requirements:

- One configured destination, `https` only, TLS with platform certificate validation and no option to disable it; no redirects; hostname pinned to the configured value; optional certificate pin.
- Authentication by token or client certificate held in the Windows credential store, never in the database, configuration file or logs; rotation and revocation commands.
- Payload: Minimal class by default; each extra field an explicit opt-in; a preview command shows the exact bytes that would be sent; the signed envelope (HMAC) carries `delivery_id`, timestamp and sink id so that the receiver can reject replays.
- Audit: each delivery outcome recorded (success, failure code, bytes, destination id), summarised per batch if volume demands it, never silently omitted.
- Controls: rate and size limits, circuit breaker, a global egress switch in the UI, offline operation unaffected by any failure.
- Lives in `Matter.Delivery.Remote`, the only assembly allowed network types, so the existing "no network reference" test on `Matter.Detection` and `Matter.Alerts` still holds.

## 5. Failure behaviour

| Failure | Result | Alert fate |
|---|---|---|
| Sink throws | Caught at the dispatcher boundary (a narrow, documented exception handler), counted, retried | unchanged |
| Sink hangs | Cancelled at the timeout (default 5 s); a sink that ignores cancellation is isolated on its own task and the sink is circuit-broken | unchanged |
| Sink returns success but did nothing | Undetectable by MATTER; the local list remains authoritative | unchanged |
| Sink returns huge or malformed output | Truncated to the declared cap, logged as an error code | unchanged |
| Sink tries to re-enter the writer | Not possible: it has no reference to it | |
| Dispatcher crash | Restart resets InFlight to Pending | unchanged |
| Subscriber slow | Hint dropped, subscriber told to resync | unchanged |
| Outbox full (cap) | New outbox rows for that sink are marked Cancelled with a reason and a counter; the alert is still stored; health Degraded | unchanged |
| Database unavailable | No delivery occurs (outbox is in the database); alerts follow the pending-queue path in the design document, and in-process subscribers receive hints from the pending queue marked "unpersisted" | held in queue or spool |

## 6. Data flow

```
 DetectionEngine
     │ AlertCandidate
     ▼
 AlertService ──validate──> Writer ──BEGIN IMMEDIATE──> alert + audit + outbox ──COMMIT──> AnchorWriter (periodic)
     ▲                                                              │
     │ Transition(request)                                          ▼
 IPC command pipe  <────────── read pipe <──── reader connections  Dispatcher ──> LocalSubscription ──> UI process ──> toast
 (identity from OS)           (cursor lists)                                  └──> (future) RemoteSink ──> configured HTTPS endpoint
```

Trust boundaries: engine to service (in process, trusted code); service to pipe clients (untrusted input, authenticated identity); service to notification (UI session, display only); service to remote (outbound, explicit configuration).

## 7. Threats specific to delivery

| Threat | Mitigation | Residual |
|---|---|---|
| IPC impersonation of the server | `FirstPipeInstance`, explicit DACL, client checks server identity | Windows only, unverified until tested there |
| IPC impersonation of a client or privilege escalation | OS-derived identity; role check in the service; separate admin pipe; Denied attempts audited | Same-user malware can use the user pipe's Operator rights, so Operator transitions are ones a malicious same-user process could also do; High severity closure requires a note and is visible in the history |
| Replay of a transition | Unique `request_id`, expected version, per-connection nonce | |
| Notification spoofing | Fixed template, no evidence text, no state-changing actions, authoritative list in app | Lookalike apps |
| Alert flood to DoS the user | Coalescing, rate limits, dedup | |
| Sink as data exfiltration path | Data classes, compiled-in sinks only, remote disabled by default and separately reviewed | Trusted in-process code |
| Credential theft for a remote sink | Store only in the OS credential store, rotate, scope tokens to submit-only | Administrator compromise |
| Malicious or buggy sink blocks others | Per-sink task, timeout, circuit breaker | |

## 8. Acceptance criteria

- DA-1 With every sink disabled, alerts are stored, listable and transitionable.
- DA-2 A thrown exception, a timeout and a permanent failure in a sink each leave the alert unchanged and other sinks unaffected.
- DA-3 Restart resets InFlight and does not renotify Delivered rows.
- DA-4 A subscriber that stops reading never delays the writer and recovers by cursor.
- DA-5 No sink class can read fields outside its data class (projection test per class).
- DA-6 Notification text is built only from the fixed template and Minimal fields; fuzzed rule titles with control and bidirectional characters render safely.
- DA-7 The assemblies `Matter.Alerts` and `Matter.Storage` reference no network assembly. Only `Matter.Delivery.Remote` may, and does not exist in M6.
- DA-8 Pipe tests (Windows only, skipped and reported as skipped elsewhere): identity from the connection, unauthorised role refused, oversize and malformed messages refused, remote client refused.
