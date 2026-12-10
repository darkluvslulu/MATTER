# Alert operations benchmark plan (proposed)

Status: proposed. No benchmark has been written or run. Every number below is a hypothesis to be tested, chosen to give a pass or fail threshold, and is not a result and not a promise. ADR-0012 and `docs/PERFORMANCE_REQUIREMENTS.md` apply: no performance claim without a recorded result; regressions beyond 10 percent on a budgeted metric need justification.

## 1. Project

`Matter.Benchmarks` console project (not shipped). Two parts:

1. Workload harness (no new dependency): deterministic workload generator, `Stopwatch` timing, own percentile calculation, process counters, and a JSON and Markdown report writer.
2. Micro-benchmarks (BenchmarkDotNet): optional, only after a dependency review under `docs/DEPENDENCY_POLICY.md` (decision D-8). Development-only, never referenced by shipped projects.

CI runs a short smoke profile to prove the harness works; the numbers from shared CI runners are never recorded as results.

## 2. Reproducibility requirements

- Fixed seeds and a workload definition that is a versioned file; the harness prints a hash of the generated workload so two runs can prove they used the same input.
- Environment record stored with every result: git commit, build configuration, .NET runtime, OS build and patch level, CPU model and cores, RAM, storage type and free space, filesystem, power plan, antivirus state (Defender real-time on or off), virtualisation, SQLite version, the effective pragmas, database file and WAL sizes at start and end.
- Release build only; warm-up discarded (default 10 percent or 5 seconds); a freshly created database per run, on a path declared in the record; page cache state declared (warm or cold).
- At least 5 runs per workload; report median and range, not the best run. Runs that include other heavy processes are rejected by a pre-check of CPU idle.
- Disk-full and crash scenarios use deterministic mechanisms (`PRAGMA max_page_count`, a seeded kill point) rather than filling a real disk, plus one documented manual run on a small volume.
- Results are stored as artefacts (JSON plus Markdown) with the environment record. A result without its record is invalid. Comparisons are only between runs on the same reference machine and configuration.
- Reference machine: not yet agreed (`PERFORMANCE_REQUIREMENTS.md` says so). Until it is, no result may be quoted as MATTER's performance.

## 3. Metrics

| Group | Metrics |
|---|---|
| Latency | p50, p95, p99, max per operation, measured from request to commit (service) and request to response (IPC) |
| Throughput | Operations per second sustained over the measured window; peak burst rate and time to drain |
| Resources | Process CPU time per operation, working set peak, managed allocation per operation, GC collections by generation, thread count |
| Storage | Database size, WAL size and checkpoint behaviour, bytes written (OS counter), commits per second, rows per table, audit bytes per transition |
| Reliability | Conflict rate, `SQLITE_BUSY` count, retry count, dropped candidates (must be zero unless the workload injects overload), dead letters |
| Recovery | Start-up time split into open, `integrity_check`, audit verify, anchor check, seal verify, outbox reset |

## 4. Workloads

| Id | Workload | Parameters | Question it answers |
|---|---|---|---|
| W1 | New-alert creation (alert, audit, outbox, checkpoint in one transaction) | rates stepped from 10 to saturation; 1, 4 sinks | Sustained creation rate and p99 under `synchronous=FULL` |
| W2 | Dedup merge storm | one hot identity, then 10,000 identities; 1,000 to 20,000 candidates per second offered | Merge cost; whether batching is needed |
| W3 | Transitions | 1, 8, 32 threads; same alert versus different alerts | Throughput, conflict rate, fairness, writer queue wait |
| W4 | Reads | list pages of 50 at 1k, 10k, 100k, 1M alert rows, filters by state and severity, cursor paging | p95 of list and get; index adequacy |
| W5 | Outbox dispatch | fake sinks: instant, 50 ms, 5 s, failing 50 percent, hanging | Dispatcher throughput; isolation between sinks |
| W6 | Start-up recovery | audit rows 10k, 100k, 1M; alerts 10k, 100k; with and without anchors | Time of each phase; how linear it is; whether incremental verify is required |
| W7 | Retention | at cap, purging 10k closed alerts while ingesting | Purge duration; writer stall |
| W8 | Outage and overflow | database made unavailable, then flood at 1,000 candidates per second, then restored | Queue and spool behaviour; drops counted; drain time |
| W9 | End-to-end mixed | synthetic telemetry ingest at the M3 target rate plus alerts at a configured rate, shared versus separate write connection | Interference; decides D-9 |
| W10 | Anchors | write and verify at intervals of 1 s, 10 s, 60 s | Cost and the exposure window |
| W11 | Crash soak | 1,000 randomised kills | Invariant violations (target zero), recovery time |
| W12 | Long idle | 24 hours with a trickle of alerts | Memory growth, WAL growth, checkpoint behaviour |

## 5. Hypotheses (unmeasured)

These are targets to test, written before any measurement so that the test can fail.

| Id | Hypothesis | Rationale | Fails if |
|---|---|---|---|
| H-1 | W1 sustains at least 200 alert creations per second on a SATA or NVMe SSD with `synchronous=FULL`, p99 under 50 ms at 50 per second | One fsync per commit bounds throughput; real alert rates are far lower than this | Below the target, so batching or group commit needs a design |
| H-2 | W2 sustains at least 2,000 merges per second when batched 100 per transaction | Merges are cheap, unaudited updates | Below the target |
| H-3 | W3 conflicts resolve with no lost update and p99 under 100 ms with 8 threads | CAS in a single writer queue | Any lost update (hard failure); latency over target |
| H-4 | W4 list of 50 rows p95 under 20 ms at 100,000 alerts | Covering index on state, severity and sequence | Over target, then indexes change |
| H-5 | W5 a hanging sink does not reduce another sink's throughput by more than 10 percent | Separate task per sink | Over 10 percent |
| H-6 | W6 audit verify of 1,000,000 rows completes under 60 seconds; if not, full verify at start is replaced by incremental verify | Linear hashing cost; unknown on this hardware | Over 60 s |
| H-7 | W8 loses zero candidates for outages up to the queue capacity and counts all beyond it | Bounded queue plus spool | Any uncounted loss (hard failure) |
| H-8 | W9 telemetry ingest rate drops by less than 10 percent when alerts are written on a separate connection at 20 per second | Independent connection | Over 10 percent |
| H-9 | W12 working set growth under 5 percent over 24 hours | Bounded structures | Over target indicates a leak |
| H-10 | Idle MATTER alert components add under 1 MB working set and no measurable CPU | Idle target P-1 and P-2 | Over target |

Hard failures (data loss, invariant violation, uncounted drop) are failures regardless of speed. Latency and throughput targets can be revised only with a recorded measurement and a note explaining why.

## 6. Retention and growth tests

- Fill to the closed-alert cap and past it; confirm oldest-first removal, live alerts untouched, purge audit record, and database file size stabilising (note SQLite does not shrink the file without `VACUUM`; the plan measures free pages and defines when a maintenance `VACUUM` is allowed).
- Audit growth model: record bytes per transition and project growth for stated alert rates; no claim about real rates.
- Evidence size distribution using worst-case synthetic evidence (the 64 KiB cap) to find the practical row cap.

## 7. Reporting

Each report states: workload, parameters, environment record, runs, median and range of each metric, comparison with the hypothesis (met, not met), and anomalies. Reports say "on this machine" and do not generalise. The first run on the Windows reference machine defines the baseline; later runs compare to it with the 10 percent rule.

## 8. Acceptance

- BA-1 Every workload has a definition file, a seed and a workload hash.
- BA-2 A result cannot be produced without writing the environment record (the harness refuses).
- BA-3 Re-running a workload with the same seed produces the same operation sequence (tested).
- BA-4 Hard-failure checks (invariants, drop accounting) run inside every workload, including smoke runs.
- BA-5 No benchmark result is added to documentation without its record, and nothing here is cited as a result until measured.
