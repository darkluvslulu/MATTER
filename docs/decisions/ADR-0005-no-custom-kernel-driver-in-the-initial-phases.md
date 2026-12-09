# ADR-0005: No custom kernel driver in the initial phases

- Status: Accepted
- Date: 2026-12-09

## Context

Pre-execution blocking and tamper-proof self-protection normally need kernel components.

## Decision

Do not develop or ship a kernel driver until: a threat-model-driven need is documented, a driver signing and attestation path exists, a recovery and boot-safety design exists, and a dedicated ADR is accepted. Consequently MATTER is initially a detection-and-response platform. Features that need a driver (MTP-010) are `Deferred`, and product wording must not imply prevention capabilities that depend on one.

## Alternatives considered

Early minifilter (high risk of system instability and a large security surface; requires Microsoft signing); ELAM/PPL (requires Microsoft partner enrolment).

## Consequences and risks

Honest limitation: an administrator-level attacker can stop user-mode protection. Mitigations are watchdog, tamper detection and fail-safe reporting, not prevention.
