# Dependency Policy

## 1. Admission rules

A new dependency needs: a stated purpose that the platform cannot reasonably meet; alternatives considered; licence compatible with Apache-2.0 (ADR-0002); maintenance evidence (recent releases, active issue handling); security review (parsing untrusted data, native code, network access, transitive tree); performance impact; and an owner. The review is recorded in the pull request and, for major dependencies, in the table below. Production projects currently have no third-party dependencies.

## 2. Technical controls

- Central package management with exact versions (`Directory.Packages.props`), transitive pinning enabled.
- Lock files committed; CI restores with `--locked-mode`.
- Single package source (nuget.org) with source mapping; no ad-hoc feeds.
- NuGet audit enabled at all severity levels; CI fails on known vulnerable packages, including transitive ones.
- Dependabot weekly for NuGet and GitHub Actions. GitHub Actions are pinned to full commit SHAs with the version in a comment; Dependabot proposes updates.
- Licence audit: SBOM generation and licence allow-list check planned before first release.

## 3. Licence allow-list

Allowed: MIT, BSD-2/3-Clause, Apache-2.0, ISC, public domain/CC0. Needs ADR: MPL-2.0, LGPL (dynamic linking). Disallowed: GPL, AGPL, SSPL, commercial or source-available without redistribution rights.

## 4. Evaluated technologies

Versions checked on 2026-12-09 against official or registry pages.

| Technology | Purpose | Alternatives | Security | Performance | Licence | Maintenance | Decision |
|---|---|---|---|---|---|---|---|
| .NET 10 / C# 14 | Runtime, language | .NET 11 STS, native languages | Monthly servicing, many CVEs fixed per year; patch promptly | JIT startup cost; measure | MIT | LTS to Nov 2028; latest seen 10.0.15 runtime, SDK 10.0.405 | Adopt (ADR-0018) |
| Avalonia 12 | Desktop UI | WinUI 3, WPF, MAUI | UI in unprivileged process; skia native deps | Higher memory than minimal UI; measure | MIT | 12.2.1 released 1 Dec 2026; targets .NET 8/10 | Adopt later (ADR-0017) |
| ETW via TraceEvent 4.0.2 | Windows event tracing | Raw ETW P/Invoke, Sysmon | Needs privilege; parse untrusted payloads carefully | Efficient if sessions filtered | MIT (verify at adoption) | Microsoft-owned, .NET Standard 2.0 | Spike first (ADR-0003) |
| Windows file/process APIs | File feed, process info | Minifilter | Same-user race conditions (TOCTOU) | Good | OS | OS | Adopt |
| SQLite via Microsoft.Data.Sqlite 10.0.x | Local store | LiteDB, ESE | SQL injection if misused; file tamper | Fast with WAL | MIT (SQLite public domain) | Maintained with .NET | Adopt Phase 1 (ADR-0016) |
| YARA-X 1.25.0 | Rule matching | YARA 4.x, custom | Native parser in isolated worker | Reported faster than YARA; measure | BSD-3-Clause | Active, frequent releases | Spike (ADR-0007) |
| System.Diagnostics.EventLog 10.0.0 | Read Windows Event Log | P/Invoke wevtapi, WMI, Sysmon | Parses untrusted XML in our code (DTD off, bounds); API enforces log ACLs | Polling; measure | MIT | Part of the .NET platform | Adopt, Windows project only (ADR-0024) |
| SHA-256 (System.Security.Cryptography) | File identity | BLAKE3 | Platform crypto | Hardware accelerated | MIT | .NET | Adopt |
| Authenticode (WinVerifyTrust) | Publisher trust | Managed chain checks | Revocation and TOCTOU handling | Cache | OS | OS | Adopt (ADR-0008) |
| xunit.v3 4.0.4 | Tests | MSTest, NUnit | Test-only | n/a | Apache-2.0 | Active | Adopted (ADR-0019) |
| GitHub Actions + CodeQL | CI, SAST | Azure DevOps | Pin actions, least-privilege token | n/a | Service | Active | Adopt |
| .NET analysers (SDK built-in) | Static analysis | Meziantou, Roslynator | Build-time only | None at runtime | MIT | With SDK | Adopt built-in; add others when needed |
| BenchmarkDotNet 0.15.8 | Benchmarks | Custom harness | Test-only | n/a | MIT | Active | Adopt Phase 1 |
| Serilog / MS.Extensions.Logging | Logging | Own | Log injection, secrets in logs | Moderate | Apache-2.0 / MIT | Active | Prefer Microsoft.Extensions.Logging (10.0.x) when needed |

## 5. Currently resolved packages

Test-only: xunit.v3 and its transitive packages, in the test projects. Review `packages.lock.json` files for the exact set. `Matter.Contracts`, `Matter.Core` and `Matter.Diagnostics` have no third-party dependencies. `Matter.Storage` references `Microsoft.Data.Sqlite` 10.0.16 (MIT) and its transitive SQLitePCLRaw packages 2.1.14 (Apache-2.0); see ADR-0021. `Matter.Telemetry.Windows` references `System.Diagnostics.EventLog` 10.0.0 (MIT); see ADR-0024. `Matter.Telemetry` has no third-party dependencies.

Known telemetry-bearing transitive packages (test projects only): `Microsoft.Testing.Extensions.Telemetry` and `Microsoft.ApplicationInsights`, pulled in by xunit.v3. They are disabled with `TESTINGPLATFORM_TELEMETRY_OPTOUT=1` (set in CI). See the amendment in ADR-0013. A CI check that no production project references these packages is planned.
