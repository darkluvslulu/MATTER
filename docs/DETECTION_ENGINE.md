# Detection engine (Milestone 5)

Status: experimental foundation. Everything here is validated only on synthetic telemetry written by the project's authors. MATTER does not currently provide antivirus protection, and nothing in this milestone should be described as protection. See ADR-0027 and ADR-0028.

## What a detection means

A detection is a reviewable statement that observed telemetry matched a rule's logic. It is not proof of compromise. Every alert carries that statement (`Alert.Interpretation`), and the library has no way to act on an alert: no terminate, quarantine, delete, block or isolate path exists, and a structural test enforces that no public name implies one. The only detection method is a deterministic rule. No model, score threshold or cloud lookup can produce, upgrade or act on an alert.

## Data flow

```
collectors -> telemetry pipeline -> storage sink -> ProcessIntelligenceSink -> DetectionSink -> DetectionEngine -> alerts (in memory)
```

`DetectionSink` evaluates a batch only after the inner sink reports success, so a failed write is never evaluated and a redelivered batch is recognised by event id (bounded memory) and not counted twice. The process table is already updated when detection runs, so rules can ask for process context without waiting.

## Rule contract

A rule is a native C# class that supplies:

- A manifest: id, semantic version, title, description, rationale, author, accepted input kinds, maximum severity, maximum confidence, maturity, a resource budget, and known limitations. The manifest has a SHA-256 fingerprint recorded in alert provenance.
- A validation pack (see below).
- `Evaluate(context, input)`, which receives a typed input and a `RuleContext`.

The context offers bounded state (counters, timed stores, LRU maps), process lookups (process, parent, ancestors, children), work-unit charging, and `Emit(Finding)`. It offers nothing else: no file system, network, clock other than event time, or response operation.

Typed inputs: process started, process exited, process enriched, service installed, scheduled task, logon. A rule declares which kinds it accepts; the engine does not call it for others.

## Compatibility and enablement

On registration the registry checks the engine API version, the manifest's required API range, that inputs are known, that the budget is within hard maximums, that the maturity is permitted (only `Experimental` is accepted; `IndependentlyValidated` is refused because no independent validation exists), the id format, duplicate id and version, and, by default, that the rule's own validation passes. Rules register disabled. Enabling and disabling are explicit and atomic with respect to evaluation. A faulted or quarantined rule cannot be re-enabled without being re-registered.

## Correlation and time windows

Rules correlate through three bounded primitives, each with a capacity declared in the manifest:

- `TimeWindowCounter`: per-key counts inside a sliding window, with a cap on keys and on entries per key.
- `TimedStore`: keyed items with expiry, searchable for earlier or later partners, so correlation works whichever event arrives first.
- `LruMap`: bounded key-value state.

Windows use event time, not wall-clock time. Late and out-of-order events are handled within the window; events older than the window are ignored rather than counted. The engine verifies at registration and at runtime that a rule never holds more state than it declared.

## Process relationship analysis

Process identity is PID plus start time (M4), so PID reuse cannot join two unrelated processes. Rules use the M4 relationship table for parent, ancestors and children. Parent is the reported parent, which is not necessarily the creator, and roles are derived from file names, which an attacker can choose.

## Scoring, severity and confidence

Findings carry evidence items, each with a code, a plain description, facts and points. The score is the clamped sum of points, with per-item and per-alert caps, so a score always lists what produced it. Severity (how much matters if the rule is right) and confidence (how likely the rule is right) are separate fields set by the rule and independently clamped to the manifest maximums. A score never changes either one. Findings below `MinScoreToAlert`, or with malformed evidence, are rejected and counted by reason.

## Alerts, deduplication and lifecycle

An alert is keyed by rule id and the rule's dedup key. A repeat inside `DedupWindow` merges: the occurrence count rises, the latest evidence and event references are kept, and severity and confidence only rise. Dismissed alerts suppress identical repeats for the window. Lifecycle states are Open, Acknowledged, Dismissed (with a reason), Resolved and Expired, with allowed transitions enforced, an actor and a note recorded for each, a bounded history per alert, an expiry sweep, and bounded storage. When full, closed alerts are evicted first and a new alert may be dropped and counted rather than displacing an open one.

## Provenance

Every alert records the rule id, version and manifest fingerprint, the engine version, the detection method, the inputs seen, the triggering events with collector, source and event ids, and data-quality notes (for example a missing parent). A reviewer can reconstruct why an alert exists without trusting the engine's summary.

## Resource budgets

- Per rule: work units per evaluation, state entries, and a wall-time limit. Work units are charged by the rule as it scans, so they are deterministic and testable.
- Per event: total work units across all rules; rules are skipped and counted once the budget is spent.
- Per finding: caps on findings, evidence items, facts and text length (text is truncated and counted).
- A rule that exceeds its work budget has that evaluation abandoned. A rule that throws is faulted. After `MaxConsecutiveFaults`, or repeatedly exceeding the time limit, it is quarantined (disabled). Budgets are cooperative: a rule that loops without charging cannot be pre-empted, only caught afterwards if it is slow.
- Alerts, remembered event ids, history and provenance are all bounded.

## Offline operation

The library has no network or process-launching dependency, and a test checks its references. Rules and packs ship in the assembly.

## Validation

Every rule must ship, and the registry and a test suite verify:

- Positive cases with expected evidence codes and score range.
- Negative cases that must not alert.
- Regression cases that name the defect or boundary they protect.
- A benign corpus of ten synthetic scenarios run against every rule. A rule's alert on a scenario is a failure unless the pack declares that scenario as a known false positive with a reason, and a declaration that no longer fires also fails, so declarations stay honest.
- Known limitations, written in the manifest.
- Performance measurement: work units (deterministic) and elapsed time (this machine only), compared with the declared budget.

`ValidationReportWriter` renders the result as Markdown. Set `MATTER_VALIDATION_REPORT_PATH` when running the tests to write it.

## Experimental rules

| Id | Idea | Declared false positive |
|---|---|---|
| MATTER.EXP.PROC.0001 | An Office-family process starts a script interpreter | Administrator macro running cscript from Excel |
| MATTER.EXP.PROC.0002 | Eight or more interpreters from one parent within 60 seconds | Build system spawning many shells |
| MATTER.EXP.PERSIST.0003 | A service is installed from a user-writable path and that image starts within 15 minutes | Per-user updater service in AppData |

All are marked experimental in id, title and manifest, cap confidence at Medium, and are not enabled by default. Their thresholds are placeholders chosen by the authors, not measured.

## Measured on this development machine (synthetic, single run)

Per-evaluation work units, maximum: 2 of a budget of 50 (PROC.0001), 3 of 60 (PROC.0002), 4 of 60 (PERSIST.0003). Mean elapsed time per evaluation was between 0.3 and 1.7 microseconds, maximum between 3.7 and 13.5 microseconds. Fifty thousand synthetic events through all three rules stay within the alert, state and work bounds in the scale test. These are not benchmarks and say nothing about Windows production load; the dedicated benchmark project is still planned.

## Not implemented

- Any response or remediation, and any approval workflow for one.
- Sigma-subset or other rule files, a rule parser, rule signing and rule updates (ADR-0011 is not implemented by this milestone, so the untrusted-input parsing and fuzzing work remains).
- Persistence of alerts, or inclusion in the audit chain: alerts are lost on restart.
- User interface or IPC for alerts, ATT&CK mapping, baselining, file, registry, network or script inputs.
- Any AI or model component.
- Independent validation, real-world false positive rates, and Windows execution of the Windows-specific inputs.

## Limitations inherited from earlier milestones

Windows-only code has not been run locally, signatures are unverified, command lines are not collected, snapshot collection misses short-lived processes, name-based roles can be spoofed, and the reported parent may not be the creator. Service path matching is on path text only.
