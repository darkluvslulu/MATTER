# ADR-0014: Detection effectiveness claims

- Status: Accepted
- Date: 2026-12-09

## Context

Unsupported detection claims are an ethical and legal risk.

## Decision

No claim of detection rate, protection level or comparison with other products is made without a published methodology, corpus description, software version and date. Until such results exist the project states that it does not provide verified protection. Harmless test artefacts (EICAR, purpose-built simulators) are used for pipeline validation; real malware is handled only in isolated VMs.

## Alternatives considered

Marketing-style claims (rejected).

## Consequences and risks

Independent lab evaluation is a long-term goal, not a prerequisite for early releases.
