# Security Boundaries

## 1. Trust zones

| Zone | Components | Trust |
|---|---|---|
| Z0 Kernel/OS | Windows, ETW, WFP, SCM | Trusted base; observed but not verified |
| Z1 Privileged service | Matter.Service, storage, quarantine | Highest MATTER trust; minimal surface |
| Z2 Restricted workers | Scan worker (planned) | Low trust; handles hostile content; no network, no write outside scratch |
| Z3 User context | Matter.Agent, Matter.Desktop | Untrusted by service; same-user malware can reach it |
| Z4 External data | Files, network data, update bundles, rule files, imported feeds, AI output | Hostile until validated |

Data crosses zones only through validated, size-bounded messages. Locally originated events are not trusted because of where they came from (Principle: never assume an event is trustworthy because it is local). The `EventTrust` field in `Matter.Contracts` records how far an event has been verified; only the service may raise it.

## 2. Rules

1. Every privileged operation is authorised in Matter.Service against the authenticated caller identity and policy. UI state and message claims grant nothing.
2. Authorisation is default-deny per command; commands are enumerated in a registry with required principal and audit class.
3. Hostile content is parsed only in Z2. A worker has: job object limits (memory, CPU time, process count), restricted token, no outbound network, a scratch directory, a hard timeout, and no handle to the event store.
4. Verification precedes parsing for signed content (updates, rule bundles, policy).
5. Failure never widens trust: any validation, signature, timeout or storage error yields Unknown/Degraded plus a recorded event.
6. Secrets are never logged, never placed in command lines, and never included in diagnostics bundles.
7. Destructive actions require a persisted plan and audit record before execution (RSP-001, RSP-007).

## 3. Privileged operations register

Each privileged operation must appear here before it is implemented. Currently none is implemented; planned entries:

| Operation | Why privileged | Authorised callers | Audit |
|---|---|---|---|
| Start ETW kernel sessions | Admin/SYSTEM required | Service only | Session start/stop events |
| Add/remove WFP filters | Admin required | Service on policy or admin command | Filter id, owner tag, reason, expiry |
| Terminate process | Needs SeDebug-level access | Service per approved plan | Plan id, image, start time |
| Move file to quarantine / restore | Access to arbitrary paths | Service; restore needs administrator | Hash, path, plan id |
| Modify persistence entries | HKLM and service control | Service per approved plan with backup | Entry backup id |
| Write event store, policy, rules | Protected directory | Service only | Hash chain |
| Apply update bundle | Replaces detection content | Service after signature verification | Version, signer, result |
| Change settings or exclusions | Alters protection | Administrator via admin pipe | Old/new values |
| Read process memory | Handle access | Service on-demand with allow-list | Target, bytes read |

## 4. IPC rules

- Local named pipe created by the service, remote clients rejected, explicit DACL (ADR-0015).
- Separate user pipe (status, read-only queries, requests that the service may refuse) and admin pipe (configuration, response approval).
- Client identity from the OS connection; PID checked together with process start time.
- Message size limit, schema validation, rate limit per client, per-command authorisation, no deserialisation of polymorphic types from untrusted data.
- Replay and ordering: each request carries a nonce and a per-connection counter for state-changing commands.

## 5. Storage protection

- Directory under ProgramData with ACL for SYSTEM and Administrators only; per-user data outside it.
- Hash-chained event/audit tables; verification on start and periodically; failures raise a health event.
- Quarantined content is stored non-executable, with a renamed extension and no execute permission.
- Limits: an administrator or SYSTEM-level attacker can alter storage; MATTER detects but cannot prevent.

## 6. Service hardening

Service SID restricted privileges (remove unneeded privileges), recovery actions on failure, ACL denying stop/config to non-administrators, signed binaries, integrity manifest verified at start, no loading of DLLs from user-writable locations, DLL search path restricted. Secure Boot compatibility: MATTER ships no boot-time code and no unsigned drivers, so it does not alter Secure Boot; the posture check (SYS-006) only reports state.

## 7. Code signing, updates, rollback, recovery

Releases are signed; bundles signed with a separate key; version numbers monotonic; previous good version retained. Recovery procedure (to be written and tested): safe-mode start with protection disabled-by-user only, database rebuild from backup, bundle rollback to last good, uninstall removes WFP filters and quarantine access controls. Details in ADR-0006.
