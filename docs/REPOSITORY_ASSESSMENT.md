# Repository assessment

Date: 2026-12-09. Baseline: `main` at `856fc8e`. Scope: the GitHub repository darkluvslulu/MATTER as it exists, inspected before Milestone 1 changes. Statements below are findings from inspection or from commands run, not claims about product capability.

## 1. Current state

MATTER is a documentation-led foundation with a very small amount of code. There is no service, agent, UI, storage, scanner, or any Windows-specific code. No security capability exists yet; two catalogue entries are marked Tested (EDR-001, PRF-001) at unit level only.

| Area | State |
| --- | --- |
| Code (baseline) | `Matter.Contracts` (SecurityEvent and validator), `Matter.Core` (BoundedEventBuffer); 33 tests |
| Code (Milestone 1, on branch, uncommitted) | `Result`/`OperationError`, health and audit contracts, `Matter.Diagnostics` fail-closed aggregator; 91 tests |
| Build | .NET SDK 10.0.x pinned by `global.json`, C# 14, nullable, warnings as errors, latest-recommended analysers, locked restore, NuGet audit |
| Docs | Architecture, requirements, threat model, data flow, security boundaries, performance, testing, dependency policy, roadmap, build brief, 19 ADRs, generated catalogue of 141 features |
| CI | Windows build and test, CodeQL, Dependabot |
| Branding | User's README, logo and ecosystem names preserved |

## 2. Architecture and dependency graph

```
Matter.Contracts        (no dependencies)
Matter.Core             (no dependencies)
Matter.Diagnostics      -> Matter.Contracts
Tests -> their library; xunit.v3 only third-party package, test projects only
```

Planned but not existing: Service, Agent, UI, Storage, engines (see ARCHITECTURE.md). Direction is inward; no cycles. Production projects have no third-party dependencies.

## 3. Engineering weaknesses

1. Public API of the two libraries is unversioned and no public-API analyser is in place.
2. No logging, configuration or DI conventions decided (needs dependency review).
3. No code coverage measurement; no mutation or property testing.
4. Windows-only behaviour (the target platform) has no tests because no such code exists yet; Linux-run verification here is not a substitute.
5. Catalogue is 141 features while README refers to 100+; wording needs reconciliation.
6. README includes competitive framing ("compete with") that the directive says needs independent evidence.

## 4. Security risks and missing controls

| Risk | Detail | Status |
| --- | --- | --- |
| Required status check absent | Ruleset requires PRs but its `required_status_checks` list is empty, so a failing CI would not block a merge | Needs repository settings change (not made) |
| Dependabot alerts and security updates disabled | Known-vulnerable dependency would go unflagged | Needs settings change (not made) |
| Actions pinned to tags | Mutable tags are a supply-chain risk | Pinned to SHAs on branch; unvalidated until CI runs |
| Test-time telemetry | xunit.v3 pulls Microsoft.Testing.Extensions.Telemetry | Opt-out in CI and docs; ADR-0013 amended; removal still open |
| Placeholder CODEOWNERS (`@matter-maintainers`) and Code of Conduct contact | Review ownership is not real | Needs owner decision |
| No SBOM, licence audit, release signing, or provenance | Required before any release | Planned |
| No IPC, service identity or audit persistence | Contracts only | Later milestones |

## 5. Documentation gaps

Closed in this milestone: ADR-0020, ADR-0013 amendment, dependency policy, testing strategy, architecture table, build brief. Still open: logging and configuration conventions, public API policy, release process, signing plan, runbook for isolated-VM testing, CODEOWNERS and conduct contacts.

## 6. CI/CD gaps

Done on branch (cannot be validated until pushed and run): SHA pinning, telemetry opt-out, format check, job timeouts. Open: coverage reporting, SBOM and licence check, a guard that production projects carry no telemetry packages, a required-check setting, artefact signing, release workflow.

## 7. Prioritised plan

1. Review and merge Milestone 1 via PR (needs your authorisation).
2. Settings: require `build-test` check, enable Dependabot alerts and updates, replace CODEOWNERS placeholder.
3. Persistence foundation: `Matter.Storage` with SQLite, schema versioning, migrations, transactions, retention, integrity tests (needs dependency review of Microsoft.Data.Sqlite first).
4. Logging, configuration and DI conventions with dependency review.
5. IPC contract and service identity requirements, then audit persistence with hash chaining.
6. Coverage, SBOM and licence checks in CI.

## 8. Files recommended for first change

`.github/workflows/ci.yml`, `.github/workflows/codeql.yml`, `src/Matter.Core/Result.cs`, `src/Matter.Contracts/{Health,AuditRecord}*.cs`, `src/Matter.Diagnostics/HealthAggregator.cs`, ADR-0013 and ADR-0020, `docs/DEPENDENCY_POLICY.md`, `CONTRIBUTING.md`.

## 9. Milestone 1 limits

Not done: SQLite persistence, logging/config/DI, IPC. Not verified: CI on the pinned actions, Windows runtime behaviour. Health and audit contracts are schemas only; nothing persists or emits them yet.
