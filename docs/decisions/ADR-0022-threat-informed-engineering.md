# ADR-0022: Threat-informed engineering as a standing requirement

- Status: Proposed
- Date: 2026-12-09

## Context

The project owner directed that MATTER be engineered using lessons from real attacks, as a permanent requirement. A first research pass is in [THREAT-RESEARCH.md](../THREAT-RESEARCH.md).

## Decision

1. Maintain five documents: THREAT-RESEARCH.md, THREAT-MODEL.md (addendum to THREAT_MODEL.md), DETECTION-COVERAGE.md, ATTACK-SCENARIOS.md, SECURITY-VALIDATION.md.
2. Every significant detection needs the fields in DETECTION-COVERAGE.md before it can be called implemented, and must be behaviour-based, not solely static-indicator based.
3. A new capability needs a threat rationale, scope, measurable value and test strategy; competitor presence alone is not a reason.
4. Research entries separate confirmed fact, suspected attribution, attacker claim and analytical conclusion, cite sources, and are reviewed when new significant incidents occur or at least every six months.
5. ATT&CK mappings pin a version and are re-verified on update.
6. Detections, response actions and platform changes proposed from this research go through separate ADRs and milestones; this ADR does not expand any existing milestone.

## Consequences

More documentation upkeep; clearer evidence for every claim; no features are added by this decision.

## Open decisions (separate ADRs)

Network telemetry source; server-role scope; protected credential-access telemetry; content-update safety; IPC anti-replay; audit anchoring; SaaS/identity log ingestion; multi-endpoint export contract; documentation naming and ATT&CK ID updates.
