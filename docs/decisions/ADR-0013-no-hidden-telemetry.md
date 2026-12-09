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

## Amendment (2026-12-09): third-party tooling telemetry

Repository assessment found that xunit.v3 (3.2.0 and later) references `Microsoft.Testing.Extensions.Telemetry`, which sends usage data to Microsoft from test runs unless disabled (documented opt-out: `TESTINGPLATFORM_TELEMETRY_OPTOUT=1` or `DOTNET_CLI_TELEMETRY_OPTOUT=1`). This is test-time tooling, not shipped in MATTER binaries (it is referenced only by test projects), but it conflicts with the spirit of this decision. Mitigation: CI sets both opt-out variables; contributors are told to set them (CONTRIBUTING.md); DEPENDENCY_POLICY lists the package as a known transitive dependency. Open follow-up: evaluate excluding the package from test projects or choosing a framework without it, and add a CI assertion that no production project references any telemetry package.
