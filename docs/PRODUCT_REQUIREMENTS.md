# Product Requirements

## 1. Purpose and scope

MATTER is a free, open-source endpoint security platform. Initial target: Windows 11 x64 (24H2, build 26100, and later; Avalonia lists 24H2 as Tier 1). Later: other Windows editions, then Linux and macOS, via platform-abstraction boundaries (TI-011).

The product combines file analysis, behavioural detection, ransomware indicators, network and browser visibility, identity and system-hardening audits, EDR and hunting, controlled remediation and optional threat intelligence. The catalogue ([FEATURE_CATALOGUE](FEATURE_CATALOGUE.md)) holds 141 candidate capabilities; the catalogue size is not a goal.

## 2. Users

| User | Needs |
|---|---|
| Security-conscious individual | Honest status, low overhead, understandable alerts, safe undo |
| Power user / researcher | Event timeline, hunting queries, rule authoring, exportable evidence |
| Small-organisation admin (later) | Signed policy, audit trail, controlled response |
| Contributor | Clear boundaries, testable components, reproducible builds |

## 3. Functional requirements (summary)

| ID | Requirement | Features |
|---|---|---|
| FR-1 | Observe process, file, registry and network activity with measured loss | BEH-001, SYS-001, NET-001, EDR-011 |
| FR-2 | Evaluate files with ordered stages and explicit Unknown/Error verdicts | MTP-001..004, FI-* |
| FR-3 | Detect behaviours via reviewable rules mapped to ATT&CK | EDR-007, BEH-*, BEH-012 |
| FR-4 | Provide ransomware indicators and safe responses | RAN-* |
| FR-5 | Store events locally in tamper-evident form with retention | EDR-003, PRF-010 |
| FR-6 | Offer remediation only through plan, approval, audit and undo | RSP-* |
| FR-7 | Operate fully offline for core protection | PRF-011 |
| FR-8 | Verify all updates cryptographically before activation | MTP-005, TI-001, SYS-009 |
| FR-9 | Present truthful protection status | PRF-007 |
| FR-10 | Continue operating when UI is closed or crashed | ADR-0001 |

## 4. Non-functional requirements

- Security: see [THREAT_MODEL](THREAT_MODEL.md) and [SECURITY_BOUNDARIES](SECURITY_BOUNDARIES.md).
- Performance: see [PERFORMANCE_REQUIREMENTS](PERFORMANCE_REQUIREMENTS.md).
- Reliability: every component has a defined degraded state; no error path may produce a Clean verdict or a green status.
- Privacy: no hidden telemetry (ADR-0013). Collected data stays local by default and has retention limits.
- Maintainability: warnings as errors, analysers, locked dependencies, tests per feature.
- Transparency: privileged operations documented in SECURITY_BOUNDARIES; decisions in ADRs.

## 5. Constraints

- No custom kernel driver in early phases (ADR-0005). Consequence: detection and response first; pre-execution prevention is Deferred.
- Cannot register as the Windows Security Center antivirus without Microsoft Virus Initiative membership (ADR-0010); runs beside Defender.
- C# and .NET 10 for core code. Native components (for example a YARA-X library, a possible AMSI shim) are isolated and documented.
- No copying of proprietary implementations, rules or branding.

## 6. Non-goals (initial phases)

Kernel-mode prevention, TLS interception, fleet management, mobile platforms, automated upload of user files, claims of certified protection, replacing Microsoft Defender.

## 7. Success measures

Measured, not promised: detection results on a published corpus with methodology (TI-012), false-positive rate on a clean corpus, idle resource use against budget, time to detect harmless simulators in the lab, zero silent-failure defects in fault-injection tests.
