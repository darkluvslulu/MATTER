# ADR-0013: No hidden telemetry

- Status: Accepted
- Date: 2026-12-09

## Context

Trust requires that data never leaves the machine without informed consent.

## Decision

All outbound network access passes through one component with a documented allow-list of endpoints. Default configuration makes no outbound connections except explicitly user-initiated or opted-in update checks. An automated network test (PRF-004) asserts this. Any telemetry feature requires a documented schema, consent flow and ADR.

## Alternatives considered

Opt-out telemetry (rejected).

## Consequences and risks

Update checks still need network; they are an opt-in or clearly disclosed feature with minimal metadata.
