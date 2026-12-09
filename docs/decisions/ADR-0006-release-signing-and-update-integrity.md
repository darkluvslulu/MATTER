# ADR-0006: Release signing and update integrity

- Status: Proposed
- Date: 2026-12-09

## Context

Compromised updates and supply-chain attacks are first-order threats.

## Decision

Releases are Authenticode-signed; build provenance is generated in CI and published with releases; intelligence and policy bundles are separately signed with an offline-held Ed25519 key distinct from the code-signing key, and carry monotonic version numbers to prevent rollback. Verification happens in the privileged service before any content is activated; the previous known-good bundle is retained for automatic fallback. Key custody, rotation and revocation procedures must be written before the first public release. Code-signing certificate sourcing for an open-source project (for example Azure Artifact Signing eligibility or a commercial OV/EV certificate) is unresolved.

## Alternatives considered

TLS-only integrity (rejected: mirror compromise); signed manifests using only the code-signing key (rejected: key conflation).

## Consequences and risks

A signing key compromise requires a documented revoke-and-rotate path. Reproducible builds are a goal (deterministic compiler setting is enabled) but bit-for-bit reproducibility is not yet verified.
