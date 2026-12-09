# Performance Requirements

All figures are targets to be measured, not guarantees (ADR-0012). No performance claim may be published without a recorded benchmark result.

## Budgets (initial)

| ID | Metric | Target | Measured by |
|---|---|---|---|
| P-1 | Idle memory, all MATTER processes combined (working set, after 10 min idle) | Under 100 MB where practical | Scripted perf counters on reference machine |
| P-2 | Idle CPU average over 30 min | Under 1% | Same |
| P-3 | UI thread blocking on service calls | Zero (all calls async, enforced by review and UI tests) | UI automation + analyser |
| P-4 | Telemetry queues | Fixed capacity per stage; memory never grows with event rate | Flood test |
| P-5 | Disk: event store + logs | Policy cap (default to be set; proposed 1 GB) | Retention tests |
| P-6 | Incremental scan: unchanged files rescanned | Zero | Fingerprint cache test |
| P-7 | Continuous full-disk scans | None; full scans only on user or schedule | Design rule |
| P-8 | Game/fullscreen impact | No scheduled scans while fullscreen; real-time sensors remain | Workload test |
| P-9 | Event-to-alert latency for harmless simulator | To be set after first sensor spike | Lab scenario |
| P-10 | Hashing throughput | To be set from benchmark | BenchmarkDotNet |

## Reference machine and workloads

Not yet agreed. Before the first published result the project must record: CPU model, core count, RAM, storage type and free space, Windows 11 build and patch level, Defender state, power plan, background software, and virtualisation if any. Proposed workload set: idle desktop, software development build, 4 K video playback, a recorded game session, a bulk file copy, an installer run, and a harmless ransomware-style simulator in a VM.

## Method

1. Release build, same hardware, three runs minimum, report median and range.
2. Micro-benchmarks: BenchmarkDotNet, run on the reference machine, results stored with environment metadata.
3. End-to-end: scripted scenarios sampling process counters at 1 Hz.
4. Regressions beyond 10% on a budgeted metric fail review until justified.

## Design rules

Bounded queues everywhere ([BoundedEventBuffer](../src/Matter.Core/BoundedEventBuffer.cs)); no unbounded caches; streaming IO with sequential hints; idle-priority workers; avoid allocation on the hot event path; measure before optimising.
