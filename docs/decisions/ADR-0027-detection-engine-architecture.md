# ADR-0027: Detection engine architecture

- Status: Proposed (implemented on a branch; awaiting review)
- Date: 2026-12-09

## Context

MATTER needs to evaluate correlated telemetry without relying only on static signatures, while keeping detections explainable, bounded and incapable of acting by themselves (ADR-0014, ADR-0022).

## Decision

1. `Matter.Detection` is a platform-neutral library that depends on Contracts, Core, Telemetry and ProcessIntelligence. It has no network, process-launching or model dependency.
2. Rules are deterministic native C# classes with typed inputs. A manifest declares version, accepted inputs, maximum severity and confidence, a resource budget, maturity and limitations. The only detection method is a deterministic rule.
3. Rules receive a `RuleContext` that provides bounded state, process lookups, work charging and `Emit`. It offers no way to act. The library exposes no response operation, and a reflection test fails if a public name implies one. Response, if ever added, is a separate component behind policy, as in the response path of DATA_FLOW.
4. Severity and confidence are separate, clamped to the manifest maximums, and independent of score. Score is the sum of listed evidence points.
5. Time windows use event time. State primitives have declared capacities that the engine enforces.
6. Evaluation is bounded per rule, per event and per finding. Budgets are cooperative; faulty or slow rules are quarantined after the fact.
7. Alerts are deduplicated by rule and key inside a window, follow an explicit lifecycle with a recorded actor, and are bounded. They are in memory only in this milestone.
8. Evaluation happens in a sink wrapper after storage and process intelligence succeed, so failed writes are not evaluated and redelivery is idempotent.
9. Rule-file parsing is not part of this decision. ADR-0011 (Sigma-subset rules) remains unimplemented, and rule files must be treated as untrusted input with fuzzing when it is.

## Consequences

A rule author can add a detection with tests but cannot make MATTER act. Rules are not user-extensible without recompiling. Alerts do not survive restart. Cooperative budgets cannot stop a rule that never charges work.

## Alternatives considered

Embedding a scripting engine for rules (rejected: unbounded execution and a large attack surface). Persisting alerts now (deferred: needs a storage schema and audit-chain decision). Letting a score trigger response (rejected by ADR-0022 and the safety rules).
