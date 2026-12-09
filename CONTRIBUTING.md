# Contributing to MATTER

## Ground rules

- Read the principles in the README, [ARCHITECTURE](docs/ARCHITECTURE.md) and [SECURITY_BOUNDARIES](docs/SECURITY_BOUNDARIES.md) first.
- Do not copy code, rules, signatures or branding from proprietary products. Implement from public documentation and standards, and state your sources in the pull request.
- Never commit live malware, credentials, or personal data. Use EICAR or purpose-built harmless simulators. Run adversarial tests only in isolated virtual machines, never on a primary machine.
- Contributions are licensed under Apache-2.0. Sign off commits (`git commit -s`) to certify the Developer Certificate of Origin.

## Workflow

1. Open or claim an issue. Security-sensitive design changes need an ADR in `docs/decisions/` before code.
2. Branch from `main` (`feature/<id>-short-name`, e.g. `feature/mtp-002-pipeline`). `main` must always build and pass tests.
3. Keep pull requests small and reviewable. Do not mix refactors with behaviour changes.
4. Include tests: positive and negative cases for every detection or validation path, plus failure-mode tests for security-critical code.
5. Update `docs/features/features.psv` status only when evidence exists, then run `python3 tools/feature_catalogue.py generate`.
6. Complete the security checklist in the pull request template. Reviewers must check authorisation, input validation, failure behaviour and logging.

## Definition of done

Code builds with warnings as errors; tests pass; no new dependency without a DEPENDENCY_POLICY review; documentation and feature status are accurate; breaking changes are called out and recorded in an ADR or changelog.

## Local checks

```
# Opt out of test-tooling telemetry (see ADR-0013 amendment)
export TESTINGPLATFORM_TELEMETRY_OPTOUT=1      # PowerShell: $env:TESTINGPLATFORM_TELEMETRY_OPTOUT = "1"
dotnet format --verify-no-changes
dotnet build -c Release
dotnet test -c Release
python3 tools/feature_catalogue.py check
dotnet list package --vulnerable --include-transitive
```
