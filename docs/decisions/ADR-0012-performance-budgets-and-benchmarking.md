# ADR-0012: Performance budgets and benchmarking

- Status: Accepted
- Date: 2026-12-09

## Context

Targets exist (idle memory under 100 MB, idle CPU under 1 percent) but the reference machine is undefined.

## Decision

Budgets in PERFORMANCE_REQUIREMENTS.md are targets, not guarantees. Reference hardware and workloads must be defined and recorded before any benchmark result is published. BenchmarkDotNet is used for micro-benchmarks and scripted scenarios for end-to-end budgets; results are stored with environment metadata.

## Alternatives considered

Ad-hoc timing (not reproducible).

## Consequences and risks

No performance claim may be made in documentation or UI until a recorded benchmark supports it.
