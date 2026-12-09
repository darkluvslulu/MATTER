# Proposed ADRs from the threat architecture audit

Status: drafts for review. These are not accepted and have no ADR numbers; numbers are assigned when each is submitted as its own change, because ADR-0020 to ADR-0022 sit on unmerged branches. None of them rewrites an existing ADR; where one extends an ADR it says so. Source: [THREAT-ARCHITECTURE-AUDIT.md](../THREAT-ARCHITECTURE-AUDIT.md).

| ID | Title | Extends or resolves | Blocks | Needed before |
|---|---|---|---|---|
| P01 | Windows telemetry capability matrix and sensor acceptance | ADR-0003 | All detections | Milestone 5 |
| P02 | Priority-aware, loss-accounted ingest | DATA_FLOW, ADR-0020 (health) | TIR-21 | Milestone 3 |
| P03 | Detection engine execution model | ADR-0011 | TIR-01 to 13 | First detection |
| P04 | Event and alert store, retention, storage facade, audit anchor | ADR-0016, ADR-0021 | TIR-14, 18, 21 | Milestone 3 |
| P05 | Process identity and lineage | none | TIR-05, 07, 08, 19 | Milestone 5 |
| P06 | Privileged IPC details: anti-replay and session binding | ADR-0015 | TIR-14, 19 | Milestone 4 |
| P07 | Response safety framework | ADR-0004, SECURITY_BOUNDARIES | TIR-18, 19 | First response action |
| P08 | Service identity and privilege separation | ADR-0001 | TIR-14, 19 | Milestone 3 |
| P09 | Policy trust root and key custody | ADR-0006 | TIR-14, 15, 22 | First signed content |
| P10 | Scope boundaries: server roles, identity and SaaS logs, multi-endpoint export | none | TIR-12, 16, 17, 20 | Any feature in those areas |
| P11 | Validation architecture: fixtures, replay, negative corpus, lab, reference machine | ADR-0012, TESTING_STRATEGY | Any detection claim | Milestone 6 |
| P12 | ATT&CK mapping policy and threat register additions | THREAT_MODEL | Governance | Next documentation change |
| P13 | Documentation structure and traceability | none | Governance | Next documentation change |

Each draft below uses the repository's ADR format: context, decision, alternatives, consequences.

## P01: Windows telemetry capability matrix and sensor acceptance

Context: ADR-0003 selects ETW and requires provider and field verification on a target Windows 11 build before any feature leaves Researching. Nothing is verified. Several detections depend on fields that may not exist (command line, image load, per-process network attempts and byte counts, device opens, event-log IDs).

Decision (proposed): produce a capability matrix per provider and field on named Windows 11 builds, recorded in the repository with the method and build numbers. A detection may be implemented only if its fields are in the matrix as verified. For gaps (LSASS handle access, file content, SMB remote origin, token abuse) the ADR records one of: unsupported and documented, alternative source with its own decision, or deferred. MATTER does not change Windows audit policy silently; a guided, user-approved change is the only route. Sysmon stays an optional later input.

Alternatives: assume provider fields from documentation (rejected, unverified); custom driver (ADR-0005).

Consequences: some detections shrink or are dropped; claims become evidence-based.

## P02: Priority-aware, loss-accounted ingest

Context: `BoundedEventBuffer` drops the newest item regardless of severity, so low-value flooding can displace alerts. DATA_FLOW requires shedding lowest priority first.

Decision (proposed): add an ingest queue type with at least three priority classes, a bounded capacity per class, per-class drop counters, per-producer sequence-gap detection and a health report that turns Degraded on any drop. High and Critical events are never shed while a lower class holds capacity. The existing buffer remains for simple uses; nothing is rewritten.

Alternatives: single queue with drop-oldest (loses evidence of the start of an attack); unbounded queue (memory exhaustion).

Consequences: ingest has a defined overload behaviour that is testable; requires a classification rule for event priority.

## P03: Detection engine execution model

Context: ADR-0011 adopts a Sigma subset plus native rules. Many planned detections need windows, counters, distinct counts, sequences, baselines and correlation, which a stateless subset cannot express.

Decision (proposed): define the native rule model, state limits (memory and time per rule), rule versioning, per-rule performance budgets, explainability fields (which events matched and why), and how worker-supplied enrichment (hash, signature, content sample) is requested. Rules are untrusted input and are fuzzed. Entropy is available only through the worker path and is marked costly.

Alternatives: code-only detections (not reviewable); external engine dependency (supply-chain and licence cost).

Consequences: bounded complexity per rule; some detections may not be expressible and are recorded as such.

## P04: Event and alert store, retention, storage facade, audit anchor

Context: only `audit_log` exists. The storage library exposes a raw connection, sets no ACL, and cannot detect truncation of the newest audit rows.

Decision (proposed): add event and alert tables with retention caps; replace direct connection use with a facade; the service creates the data directory with an owner-only ACL; an anchor of the audit head (sequence and hash) is written periodically to a second location chosen in this ADR, with the stated limit that an administrator-level attacker can still defeat it. Incremental audit verification replaces full scans.

Alternatives: encrypt the database (does not stop deletion; key management issue); remote anchor (violates offline-first).

Consequences: truncation becomes detectable up to the last anchor; added write path and failure modes to test.

## P05: Process identity and lineage

Decision (proposed): a process identity is PID plus start time plus image identity; events carry it; a bounded lineage store resolves parents; response actions target the identity and abort if it no longer matches. Contract change is versioned (`SchemaVersion`).

Consequences: prevents wrong-process action after PID reuse; adds memory cost, to be measured.

## P06: Privileged IPC details

Extends ADR-0015. Adds per-session nonce and monotonic counter on state-changing commands, a short validity window, session binding to the caller identity, a command registry with required principal and audit class, and per-caller rate limits. Messages from the user pipe never trigger privileged changes on their own. The service authors the audit actor from the authenticated identity.

Consequences: replay and forgery are rejected; the clients need session handling.

## P07: Response safety framework

Decision (proposed): action classes with policy gates; default plan-and-confirm; order of operations is audit entry, non-destructive suspend, bounded evidence capture, then any destructive step; critical-process and self denylist; per-interval action caps with automatic stop and alert; isolation with a release mechanism that does not depend on the service staying alive, and always-permit paths; restore writes to an alternate location by default; all actions reversible unless the policy explicitly allows otherwise. AI output never invokes an action.

Alternatives: fully automatic response (false-positive harm); manual only (too slow for ransomware).

Consequences: slower than a full-auto product; safer and auditable.

## P08: Service identity and privilege separation

Resolves the open "SYSTEM or a dedicated virtual service account" in ADR-0001. Decide the identity, the privileges each component needs, and whether the response executor needs a separate process or token. Include the service ACL and recovery settings.

## P09: Policy trust root and key custody

Resolves the unresolved key custody and signing-certificate items in ADR-0006: bootstrap trust root, offline key procedures, rotation and revocation, how monotonic counters are stored and protected against rollback by a local administrator, and what happens when verification fails (previous known-good bundle).

## P10: Scope boundaries

Decide, as separate recorded choices: whether server roles are in scope (web shell and server-worker detections); whether identity-provider and SaaS logs are ever ingested (this widens the threat model and trust zones); and whether a multi-endpoint export contract is offered. Default until decided: out of scope, stated plainly in product materials.

## P11: Validation architecture

Extends ADR-0012 and TESTING_STRATEGY: fixture and replay format built on `SecurityEvent`; negative corpus from the existing workload list; reference machine definition; lab rules from SECURITY-VALIDATION; a guard that no test-only ingest channel exists in release builds (TB-10); how performance results are stored.

## P12: ATT&CK mapping policy and threat register additions

Adopt the four-point policy in the audit (section 3.2): keep as-cited IDs, add current v20.1 IDs and an `attack_version`, report-only STIX check, mappings are not coverage. Add register entries for replay, downgrade, audit truncation, telemetry flooding and response misuse, and correct D-01 and D-08.

## P13: Documentation structure and traceability

Decide the naming of `THREAT_MODEL.md` and `THREAT-MODEL.md`, remove duplication with SECURITY_BOUNDARIES and DATA_FLOW (D-05, D-06), and add a check that every TIR and DET reference resolves to a defined ID.
