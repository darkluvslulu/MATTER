![MATTER](assets/matter-logo.webp)

# MATTER

### THE ENDPOINT SECURITY PLATFORM. REIMAGINED.

**An open-source security ecosystem. Engineered without compromise.**

[![Development Status](https://img.shields.io/badge/STATUS-EARLY_DEVELOPMENT-8B7CFF?style=for-the-badge)](#development-status)
[![Platform](https://img.shields.io/badge/PLATFORM-WINDOWS-0078D4?style=for-the-badge)](#technology)
[![Open Source](https://img.shields.io/badge/DISTRIBUTION-OPEN_SOURCE-white?style=for-the-badge&labelColor=171717)](#open-source)

**Built deliberately. Engineered relentlessly. Never finished improving.**

---

## 01 — The vision

MATTER is an ambitious, open-source endpoint security platform being engineered to bring together the disciplines of modern cybersecurity into one cohesive ecosystem.

Its long-term ambition is to compete with established commercial endpoint protection platforms through technical depth, architectural integrity, transparency, and relentless engineering.

Not another antivirus wrapper.

Not a collection of disconnected security utilities.

Not a pretty dashboard pretending to provide protection.

**A security platform engineered from the foundations up.**

MATTER is intended to combine:

- Antivirus and malware prevention.
- Endpoint detection and response (EDR).
- Behavioural intelligence and threat correlation.
- File, process, and network intelligence.
- Ransomware detection and protection.
- Threat intelligence and reputation systems.
- Incident investigation and response.
- Security research and controlled analysis.
- Multi-endpoint management.
- Advanced automation and AI-assisted investigation.

The ambition is substantial. The engineering will be equally substantial.

One year. Three years. Five years.

We will take whatever time is necessary to build something worth trusting.

## 02 — Engineering philosophy

> Security is not a feature. It is the foundation everything else depends on.

MATTER is being developed around ten fundamental commitments.

| Principle | Standard |
|---|---|
| Security first | Every component must be designed around explicit security requirements. |
| Engineering integrity | No shortcuts disguised as architecture. |
| Verifiable protection | Every security claim must have supporting evidence. |
| Transparency | Open development, documented decisions, visible limitations. |
| Performance | Protection must not unnecessarily compromise system usability. |
| Privacy | Local-first operation and purposeful data collection. |
| Resilience | Components must fail safely and recover predictably. |
| Modularity | Explicit boundaries, independent components, controlled dependencies. |
| Accountability | Privileged operations must be authenticated, authorised, and audited. |
| Continuous improvement | Every milestone must deliver measurable engineering progress. |

We would rather delay a feature than release something we cannot confidently defend.

## 03 — The MATTER ecosystem

MATTER is envisioned as six interconnected security disciplines.

These are planned product areas, not claims of currently implemented functionality.

| Product | Discipline | Long-term responsibility |
|---|---|---|
| **MATTER SHIELD** | Threat Prevention | Real-time protection, malware detection, heuristics, signatures, preventative controls. |
| **MATTER INTELLIGENCE** | Threat Intelligence | File reputation, threat indicators, YARA, intelligence feeds, contextual analysis. |
| **MATTER WATCHTOWER** | Behavioural Monitoring | Process activity, execution relationships, persistence, suspicious behaviour, telemetry. |
| **MATTER RESPONSE** | Incident Response | Quarantine, containment, remediation, recovery, evidence preservation. |
| **MATTER RESEARCH** | Security Research | Controlled analysis, isolated testing, detection research, adversarial validation. |
| **MATTER CONSOLE** | Security Management | Endpoint visibility, investigation timelines, security posture, policies, diagnostics. |

The objective is not to create six separate products.

It is to create one platform whose components work together through carefully defined interfaces.

## 04 — Capability landscape

The intended scope spans more than 100 proposed capabilities across twelve security domains.

| Domain | Planned capabilities |
|---|---|
| Malware prevention | Real-time scanning, scheduled scanning, signatures, heuristics, classification, PUA detection. |
| File intelligence | SHA-256 analysis, YARA integration, PE inspection, script analysis, file reputation. |
| Behavioural intelligence | Process trees, command-line analysis, suspicious execution, persistence monitoring. |
| Ransomware protection | Behaviour detection, protected folders, recovery, containment, backup protection. |
| Web protection | Malicious URLs, phishing indicators, download inspection, DNS reputation. |
| Network intelligence | Connection monitoring, suspicious DNS, C2 indicators, network detection. |
| Identity protection | Credential-access indicators, authentication monitoring, account auditing. |
| System security | Application control, attack-surface reduction, startup and service auditing. |
| Endpoint detection | Continuous telemetry, correlation, threat hunting, timelines, ATT&CK mapping. |
| Incident response | Quarantine, isolation, remediation, evidence preservation, rollback. |
| Privacy and performance | Local-first operation, retention controls, resource-aware scheduling, privacy assessment. |
| Advanced capabilities | Intelligence feeds, sandbox research, multi-endpoint visibility, AI-assisted investigation. |

**100+ proposed capabilities. One coherent platform.**

Every capability will have an independently tracked development and verification status.

`PROPOSED → RESEARCHING → DESIGNED → IN DEVELOPMENT → IMPLEMENTED → TESTED → VERIFIED`

Implementation is not verification. Compilation is not validation. A passing unit test is not proof of security.

## 05 — System architecture

MATTER is being designed around modularity, isolation, explicit trust boundaries, and independently testable components.

The architecture must support long-term evolution without allowing individual components to compromise the integrity of the wider platform.

```text
                              MATTER
                                 |
                +----------------+----------------+
                |                                 |
          MATTER DESKTOP                    MATTER AGENT
          User Interface                    Endpoint Runtime
                |                                 |
                |                    +------------+------------+
                |                    |                         |
                |                TELEMETRY                 PROTECTION
                |                    |                         |
                +--------------------+-------------------------+
                                     |
                              MATTER SERVICE
                            Privileged Operations
                                     |
                   +-----------------+-----------------+
                   |                 |                 |
               DETECTION         INTELLIGENCE       RESPONSE
                   |                 |                 |
                   +-----------------+-----------------+
                                     |
                                MATTER CORE
                                     |
                    +----------------+----------------+
                    |                |                |
                 STORAGE           POLICY         DIAGNOSTICS
```

*Conceptual architecture. Final component boundaries will be established through architecture decisions and threat-model reviews.*

### Architectural requirements

- Strict separation between the desktop interface and privileged operations.
- Authenticated and authorised inter-process communication.
- Explicit trust boundaries between untrusted input, sensors, services, and user interfaces.
- Independently testable detection and protection engines.
- Bounded telemetry collection and predictable resource consumption.
- Secure configuration and policy enforcement.
- Auditable privileged operations.
- Resilient local operation without mandatory cloud connectivity.
- Signed and authenticated updates.
- Failure isolation and safe recovery.
- No unnecessary dependence on a custom kernel driver.
- No reliance on the desktop interface for continued background protection.

The architecture must assume that individual components can fail, malfunction, or become targets of attack.

## 06 — Technology

The initial development target is Windows.

| Area | Initial technology direction |
|---|---|
| Primary language | C# |
| Runtime | .NET 10 |
| Desktop framework | Avalonia UI |
| Persistence | SQLite |
| Windows telemetry | ETW and Windows APIs |
| Detection research | YARA integration and custom analysis |
| Testing | xUnit |
| CI/CD | GitHub Actions |
| Source control | Git |

Technology choices remain subject to compatibility, security, licensing, performance, and maintainability reviews.

MATTER will not introduce technology simply because it is fashionable.

**Every dependency must earn its place.**

## 07 — Performance engineering

A security platform that makes a computer unusable is not a successful security platform.

Performance is a security and engineering requirement, not a marketing slogan.

MATTER will measure:

- Idle CPU consumption.
- Resident memory usage.
- File-scanning throughput.
- File-system overhead.
- Telemetry processing overhead.
- Event ingestion and queue pressure.
- Database performance.
- Startup and shutdown behaviour.
- Sustained system-load behaviour.
- Recovery from resource exhaustion.

Targets will be established through repeatable benchmarks and real-world testing.

We will not publish arbitrary performance numbers without evidence.

## 08 — Security and trust

MATTER itself is security-sensitive software.

It must be engineered with the assumption that an attacker may actively attempt to compromise the platform.

Threat modelling will cover:

- Protection tampering.
- Telemetry manipulation.
- Privileged-operation abuse.
- Configuration and policy modification.
- Update mechanism compromise.
- Detection evasion.
- Resource exhaustion.
- Evidence corruption.
- Dependency and supply-chain attacks.
- Unauthorised access to sensitive information.

Privileged actions must be authenticated, authorised, validated, and audited.

Experimental malware analysis and honeypot capabilities must remain isolated from normal endpoint protection.

AI-assisted analysis may support investigation, correlation, and explanation. It must never be the sole authority for critical security decisions.

## 09 — Development roadmap

MATTER is a long-term engineering commitment.

Progress will be measured through working, tested, and verified capabilities rather than feature counts or release frequency.

| Phase | Focus | Status |
|---:|---|---|
| 00 | Product vision and requirements | In progress |
| 01 | Architecture and threat modelling | Planned |
| 02 | Repository and engineering foundations | Planned |
| 03 | Endpoint agent and telemetry | Planned |
| 04 | Detection engine | Planned |
| 05 | File intelligence | Planned |
| 06 | Real-time protection | Planned |
| 07 | Behavioural monitoring | Planned |
| 08 | Incident response | Planned |
| 09 | Network intelligence | Planned |
| 10 | Desktop security console | Planned |
| 11 | Threat intelligence ecosystem | Planned |
| 12 | Security research environment | Planned |
| 13 | Multi-endpoint capabilities | Planned |
| 14 | Hardening and independent validation | Planned |

The roadmap is not a release promise.

Each phase must satisfy its engineering, testing, and security requirements before progression.

## 10 — Engineering standards

MATTER will maintain a rigorous development and verification process.

This includes:

- Architecture Decision Records.
- Threat models and security boundary documentation.
- Unit, integration, and system testing.
- Regression testing.
- Performance benchmarks.
- Static analysis and dependency auditing.
- Reproducible builds.
- Secure coding standards.
- Documented failure modes.
- Security review before significant releases.
- Independent validation as the platform matures.

### Documentation structure

| Document | Responsibility |
|---|---|
| `PRODUCT_REQUIREMENTS.md` | Product scope and requirements |
| `ARCHITECTURE.md` | System architecture |
| `THREAT_MODEL.md` | Threats and mitigations |
| `FEATURE_CATALOGUE.md` | Capability tracking |
| `DATA_FLOW.md` | Data collection and movement |
| `SECURITY_BOUNDARIES.md` | Trust boundaries and privileged operations |
| `PERFORMANCE_REQUIREMENTS.md` | Performance budgets and measurement |
| `TESTING_STRATEGY.md` | Verification strategy |
| `DEPENDENCY_POLICY.md` | Third-party dependency standards |
| `ROADMAP.md` | Development phases |

## 11 — Development status

**MATTER is in early development. It is not production-ready.**

The product vision and engineering foundations are being established before substantial security functionality is implemented.

| Component | Current status |
|---|---|
| Product vision | In development |
| Architecture | Planned |
| Threat model | Planned |
| Endpoint agent | Not implemented |
| Detection engine | Not implemented |
| Real-time protection | Not implemented |
| Behavioural monitoring | Not implemented |
| Incident response | Not implemented |
| Desktop interface | Not implemented |

MATTER must not currently be relied upon to protect a production endpoint.

It is not a replacement for established security software.

## 12 — Open source

MATTER is intended to be developed in the open.

We welcome engineers, security researchers, testers, and contributors who want to challenge design decisions, identify weaknesses, improve implementations, and help build a more transparent security ecosystem.

Open source is not simply a distribution model.

**It is an accountability commitment.**

Contributions will be evaluated against security, quality, maintainability, and testing requirements.

- [Contributing](CONTRIBUTING.md)
- [Security Policy](SECURITY.md)
- [Code of Conduct](CODE_OF_CONDUCT.md)
- [License](LICENSE)

## 13 — Responsible security research

MATTER is intended for legitimate defensive security research and endpoint protection.

Vulnerabilities should be disclosed responsibly through the process documented in `SECURITY.md`.

Testing must only be conducted on systems and environments for which explicit authorisation exists.

We will not build features intended for unauthorised access, retaliation, or destructive activity.

---

![MATTER](assets/matter-logo.webp)

# MATTER

### A LONG-TERM COMMITMENT TO BETTER SECURITY ENGINEERING.

We are not racing to release another antivirus.

We are building the foundations of something worth trusting.

**Open source. Research driven. Engineered for the long term.**

*The work speaks for itself.*

## Repository status and documentation

The sections above describe the product vision. Today the repository contains the formal specification, the architectural decision records, a 141-item feature catalogue, and two small unit-tested libraries (`Matter.Contracts`, `Matter.Core`). No sensor, scanner, detection engine, service or UI exists yet, and MATTER does not currently protect any computer. See [ADR-0014](docs/decisions/ADR-0014-detection-effectiveness-claims.md) for the rule on protection claims.

| Document | Purpose |
|---|---|
| [CORE_BUILD_BRIEF](docs/CORE_BUILD_BRIEF.md) | Start here to build the core (Phase 1) |
| [PRODUCT_REQUIREMENTS](docs/PRODUCT_REQUIREMENTS.md) | Scope and requirements |
| [ARCHITECTURE](docs/ARCHITECTURE.md) | Components, risks, open questions |
| [SECURITY_BOUNDARIES](docs/SECURITY_BOUNDARIES.md) | Trust zones and privileged operations |
| [THREAT_MODEL](docs/THREAT_MODEL.md) | Threats and mitigations |
| [DATA_FLOW](docs/DATA_FLOW.md) | Event, verdict, response and update paths |
| [FEATURE_CATALOGUE](docs/FEATURE_CATALOGUE.md) | Capabilities and statuses |
| [PERFORMANCE_REQUIREMENTS](docs/PERFORMANCE_REQUIREMENTS.md) | Budgets and method |
| [TESTING_STRATEGY](docs/TESTING_STRATEGY.md) | Test disciplines, safe sample handling |
| [DEPENDENCY_POLICY](docs/DEPENDENCY_POLICY.md) | Dependency rules and evaluated technologies |
| [ROADMAP](docs/ROADMAP.md) | Phases and exit criteria |
| [Decisions](docs/decisions/README.md) | ADRs |

### Building

Requires .NET SDK 10.0.100 or later in the 10.0.1xx band (`global.json`).

```
dotnet restore
dotnet build -c Release
dotnet test -c Release
python3 tools/feature_catalogue.py check
```

Licensed under Apache-2.0 ([LICENSE](LICENSE)). Report vulnerabilities per [SECURITY.md](SECURITY.md); contribution rules are in [CONTRIBUTING.md](CONTRIBUTING.md).
