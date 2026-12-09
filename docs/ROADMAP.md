# Roadmap

Phases have exit criteria, not dates. A phase is complete only when criteria are demonstrated by tests and documented evidence. Feature IDs refer to the [catalogue](FEATURE_CATALOGUE.md).

## Phase 0: Foundation (this repository state)
Specification, ADRs, build configuration, CI, event contract, bounded buffer. Exit: documented, building, tests passing, catalogue consistent. Status: complete pending first CI run on GitHub.

## Phase 1: Service skeleton and storage
Start here: [CORE_BUILD_BRIEF](CORE_BUILD_BRIEF.md).
Windows service host, authenticated named-pipe IPC (SYS-014), signed policy (SYS-015), SQLite hash-chained store (EDR-003), event pipeline with loss accounting (EDR-002, EDR-011), health model, process-creation sensor spike (BEH-001), integration/security/fault/benchmark test projects, reference machine defined. Exit: service survives injected faults, unauthorised IPC clients rejected in tests, idle budget measured, loss reporting demonstrated.

## Phase 2: File intelligence
Hashing, Authenticode, PE/type analysis, verdict pipeline, signed bundle verification, hash blocklist, YARA-X worker, quarantine, exclusions. Exit: EICAR detected offline in VM, zero false positives on defined clean corpus, hostile-input tests pass, updates verified/rolled back.

## Phase 3: Behaviour, ransomware, network, response
Process lineage, rule engine, ransomware indicators, connection inventory, WFP user-mode blocking, remediation planner with approval and undo. Exit: harmless simulators detected in VM lab; remediation reversible; no destructive default.

## Phase 4: Desktop and agent
Avalonia UI over IPC, truthful status, timeline, alerts, settings. Exit: UI closure does not stop protection; UI cannot perform unauthorised actions.

## Phase 5: Hunting, intelligence, ecosystem
Query language, STIX import, optional reputation, advisory AI triage, SIEM export. Exit: ADR-0013 verified by network tests.

## Phase 6: Hardening and release
Signing, provenance, SBOM, licence audit, independent review, documented recovery, published effectiveness methodology (TI-012). Exit: first public release with honest claims.

## Beyond
Other Windows editions, Linux, macOS via platform layers (TI-011); driver or MVI reconsideration (ADR-0005, ADR-0010).
