# ADR-0034: Alert benchmark methodology

- Status: Proposed (design only; nothing implemented). Decision D-8 (BenchmarkDotNet) needs approval.
- Date: 2026-12-09

## Context

ADR-0012 requires measured performance claims. M6 introduces durable writes under `synchronous=FULL`, where throughput depends on storage hardware.

## Decision

1. A `Matter.Benchmarks` console project with a dependency-free workload harness and a mandatory environment record. BenchmarkDotNet for micro-benchmarks only after a dependency review; it is development-only.
2. Workloads W1 to W12 with seeded, hashable workloads; at least 5 runs, median and range; Release builds; warm-up discarded; fresh database; declared cache state.
3. Hypotheses are written before measurement (H-1 to H-10) and may be revised only with a recorded measurement and an explanation. Hard failures (data loss, invariant violation, uncounted drops) fail regardless of speed.
4. Disk-full and crash behaviour use deterministic mechanisms (`PRAGMA max_page_count`, seeded kill points).
5. CI runs a smoke profile only. No result from a shared runner is recorded as a performance figure. No result is quoted without its environment record.

## Alternatives considered

Only BenchmarkDotNet (does not suit multi-process crash and outage workloads). Publishing CI timings (noisy, misleading).

## Consequences

No benchmark numbers exist until the harness is built and run on an agreed reference machine; until then no M6 performance statement may be made.
