# ADR-0007: YARA-X for rule matching

- Status: Proposed
- Date: 2026-12-09

## Context

Rule-based content matching is a core detection stage and YARA is a de facto standard.

## Decision

Evaluate YARA-X (Rust, BSD-3-Clause, VirusTotal) through its C API, hosted in a restricted worker process. YARA-X 1.0.0 was declared stable in June 2025, original YARA is in maintenance mode, and the latest release observed during this research is v1.25.0 (26 Nov 2026). Binding strategy is unresolved: build a minimal in-repo P/Invoke wrapper over yara_x_capi (preferred for supply-chain control) versus a third-party .NET wrapper (for example AdaskoTheBeAsT.YaraX.Interop, MIT, which at research time wraps 1.25.0). The decision requires a spike measuring scan latency, memory and timeout behaviour with pathological rules.

## Alternatives considered

Original YARA (maintenance mode, C memory-safety history); custom matcher (reinvents a mature standard); Sigma-only (different purpose, see ADR-0011).

## Consequences and risks

Native code is loaded into the worker, never the service. Native binaries must be built from a pinned upstream tag and hash-verified. Rule sets need licence review.
