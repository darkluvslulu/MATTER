# Process Intelligence

Milestone 4. Builds on the telemetry foundation (ADR-0023, ADR-0024). Decisions are in ADR-0025 and ADR-0026.

Process intelligence answers two questions from telemetry: which process is this, really, and how is it related to the others. It records facts and describes relationships. It does not detect, score, block or terminate anything. A relationship tag means "worth analysing", never "malicious".

Verification legend: Executed here means run by the automated tests on Linux in the build environment. Windows CI means the test exists and runs on the `windows-latest` runner after a push; it was not run locally. Code that exists but is covered only by a Windows CI test is unverified until that run passes.

## 1. Components

| Component | Project | Purpose | Platform |
|---|---|---|---|
| Process metadata contracts (`ProcessEnrichedPayload`, `MetadataState`, hash, signature, security context, command line info) | Matter.Contracts | Typed, validated, versioned shapes for metadata | Neutral |
| `ProcessIntelligenceEngine` | Matter.ProcessIntelligence | Bounded process table: identity, parent links, lifetime, children, image conflicts | Neutral |
| `ProcessIntelligenceSink` | Matter.ProcessIntelligence | Applies events after storage accepted them | Neutral |
| `ProcessEnrichmentCollector`, `ProcessMetadataProvider`, `FileHasher`, `CommandLineSummariser` | Matter.ProcessIntelligence | Asynchronous metadata gathering off the creation path | Neutral |
| `ProcessRoleCatalog`, `ImageLocationClassifier`, `RelationshipDescriber` | Matter.ProcessIntelligence | Descriptive context and tags | Neutral |
| `WindowsProcessInspector`, `EmbeddedSignatureReader` | Matter.ProcessIntelligence.Windows | Identity-checked handle, token properties, embedded certificate | Windows only |

Data path: `ProcessSnapshotCollector` (with `EmitBaseline`) emits start and exit events. The pipeline validates, deduplicates, orders and stores them. `ProcessIntelligenceSink` then applies them to the engine, and the engine asks `ProcessEnrichmentCollector` (through a non-blocking scheduler) for metadata. The enrichment collector emits `process.enriched` events back through the same pipeline, so enrichment is sequenced, gap-accounted and supervised like any other source. The telemetry layer never depends on process intelligence.

## 2. Process identity

Identity is `ProcessId` plus `StartTimeUtc`. A process id alone is never used as a key. The engine keeps one entry per identity and a separate index from process id to the newest identity holding it.

Parent resolution uses this rule. A child with reported parent id P resolves to the newest tracked process holding P if and only if that process started no later than the child and was not known to have exited before the child started. Reasoning: if the real parent were still alive when the child was created, no other process could hold the id. If the holder started after the child, the real parent has gone and the id was reused, which is reported as `PidReused` and never linked. This rule is sound only if start times are accurate, and an accurate start time is what the Windows API provides.

Results of parent resolution:

| State | Meaning |
|---|---|
| Resolved | Linked to a known process |
| NotObserved | The parent is not in the table (exited, inaccessible, or its event is missing or late). The child waits in a bounded list and is linked if the parent event arrives later |
| PidReused | The id is now held by a later process; the real parent is gone |
| NoParentReported | No parent id, zero (system processes) or the process's own id |

Parent versus creator: Windows reports the parent id given at creation. A process can be created with a chosen parent (`PROC_THREAD_ATTRIBUTE_PARENT_PROCESS`), so the reported parent is not always the process that created the child. The engine records the reported parent. Treating it as the creator is an analysis decision, and process-creation ETW (not yet implemented) is needed to see the real creator.

### Delivery problems handled

| Problem | Handling | Test |
|---|---|---|
| Duplicate start or exit | Idempotent; counted | Executed here |
| Exit before start | Held in a bounded list; applied when the start arrives | Executed here |
| Child before parent | Bounded waiting list; late link counted | Executed here |
| Missing exit, id reused | Old process marked exited by inference (`ExitKind.Inferred`) at the new process's start time | Executed here |
| Older process arrives after the newer one | Added as an inferred exit; the newer holder keeps the index | Executed here |
| Real exit after an inferred one | Real report replaces the inference | Executed here |
| Identical start times creating a parent cycle | Ancestry walk detects the cycle and stops | Executed here |

### Image replacement and identity change

A Windows process keeps one main image for its life; there is no exec. The engine records the first image path and first hash it sees for an identity. A later observation that disagrees is stored as an `ImageConflict` (bounded per process) and surfaces as the `ImageIdentityConflict` tag. Benign causes exist, such as differing path normalisation between sources.

Not detected: process hollowing, doppelganging, herpaderping and similar techniques where the mapped image differs from the file on disk while the reported path stays the same. The file hash is of the file at the image path at the time it was read, not of the mapped image. Detecting these needs memory or section inspection, which is outside this milestone (BEH-006, BEH-008).

## 3. Metadata

Each group reports its own `MetadataState`, so absence is explained.

| Metadata | Source | Needs | Default |
|---|---|---|---|
| Process id, start time | Toolhelp and `GetProcessTimes` | `PROCESS_QUERY_LIMITED_INFORMATION` | On |
| Parent id and identity | Toolhelp, resolved by the engine | none extra | On |
| Image path | `QueryFullProcessImageName` | `PROCESS_QUERY_LIMITED_INFORMATION` | On; can be switched off in the snapshot options |
| File hash (SHA-256) | Read of the file at the image path | File read access; not a UNC path; size at most 256 MiB | On, skipped under pressure |
| Publisher and signature | Embedded Authenticode certificate | File read access | On, unverified (see below) |
| User SID, integrity, elevation, session | `OpenProcessToken` with `TOKEN_QUERY`, `GetTokenInformation` | `PROCESS_QUERY_LIMITED_INFORMATION`; same user, or administrator for other accounts. Protected processes deny access | On |
| Command line | Not read by this milestone | See section 5 | Off, policy `None` |
| Lifetime | Start event, exit event or inference | n/a | On |

### Windows API and permission requirements

| API | Library | Access required | Failure handling |
|---|---|---|---|
| `CreateToolhelp32Snapshot`, `Process32First/Next` | kernel32 | None | Exception: the snapshot cannot be taken; the supervisor restarts the collector |
| `OpenProcess` with 0x1000 (`PROCESS_QUERY_LIMITED_INFORMATION`) | kernel32 | Same account, or administrator for other accounts. Denied for protected processes | Error 5: `AccessDenied`. Error 87: `ProcessExited`. Other: `Failed` |
| `GetProcessTimes` | kernel32 | Same handle | Creation time must equal the identity's, otherwise `IdentityMismatch`; non-zero exit time gives `ProcessExited` |
| `QueryFullProcessImageName` | kernel32 | Same handle | Null path with state `AccessDenied` |
| `OpenProcessToken` with `TOKEN_QUERY`, `GetTokenInformation` (user, elevation, integrity label, session) | advapi32 | Token query access, which can fail for system and protected processes | Security group reports `AccessDenied` or `Failed`; never retried with more privilege |
| `X509Certificate.CreateFromSignedFile` | .NET (crypt32) | File read | `NoEmbeddedSignature` when absent; `Failed` or `AccessDenied` on I/O errors |

MATTER requests no debug privilege, never uses `PROCESS_VM_READ`, never injects, and never changes access rights or audit policy. A process that cannot be opened is described as such. It is not retried with extra privilege. Windows editions: these APIs exist on all supported desktop editions. Running MATTER's collector as an unprivileged user yields many `AccessDenied` states for other accounts' processes, which is an honest limit, not a failure.

### Signature and publisher

The signature reader returns the subject and thumbprint of the certificate embedded in a file's Authenticode signature. It does not verify the signature, the certificate chain or revocation. It also cannot see catalog signatures, which cover most Windows system files, so `NoEmbeddedSignature` does not mean unsigned. The contract labels the result `EmbeddedUnverified` and the publisher must be treated as the file's claim. Real verification with `WinVerifyTrust` (including catalog lookup) is deferred; it is the next step before any trust decision may use publisher data, and no code in this milestone does.

## 4. Relationship context

`RelationshipDescriber` returns a `RelationshipContext`: role, location class, parent role and location, parent resolution, privilege relation, ancestry depth and end, role chain, and tags. By design the type has no score, severity, verdict or action field, and a test enforces that.

| Tag | Fact stated | Requires |
|---|---|---|
| OfficeApplicationStartedScriptInterpreter | Reported parent is an Office application, child is a script interpreter | Resolved parent, image names |
| BrowserStartedNonBrowser | Parent is a browser, child is not | Same. Browser helper tools and updaters will also match; a baseline is needed to judge |
| SystemBinaryNameOutsideSystemDirectory | A file name Windows ships (service host, service manager, listed utilities and inbox script hosts) runs from outside System32 | Image path |
| ServiceStartedImageInUserWritableLocation | Service manager or a service host started an image under a user profile, a temp folder or a network path | Resolved parent, image path |
| ImageInUserWritableLocation | Image is under a user profile, a temp folder or a network path | Image path. Common for legitimate per-user installs |
| IntegrityRaisedOverParent | Child integrity level exceeds the parent's | Security context for both; elevation by consent is normal |
| AccountDiffersFromParent | Child SID differs from the parent's | Security context for both; service and runas cases are normal |
| ParentNotObserved, ParentIdReused | Ancestry is incomplete | none |
| ImageIdentityConflict | Two observations of one identity disagree about its image | Two observations |

Roles come from file names only. A name can be copied by anyone, so a role is a hint to combine with location and parentage. Locations come from a pure path classifier that uses a configured Windows directory and full-prefix matching, so `D:\Windows\System32` and `C:\Windows.old\System32` are not the system directory.

The role and path lists are defaults, not a threat feed. They describe categories; they are not indicators of compromise. Per the threat-informed directive, nothing here is keyed to a static IOC.

### Requested contexts that are not available yet

| Requested context | Status |
|---|---|
| Office and script interpreters | Tag provided |
| Browsers and unexpected children | Tag provided; "unexpected" needs a baseline (BEH-011) |
| System utilities in unusual contexts | Name-outside-system-directory tag provided. Unusual parent for a utility is not provided: it needs a baseline of normal parents |
| Services and unexpected paths | Tag provided for the service manager and service hosts. Comparing a service's configured image path with the running image needs service configuration collection (event 7045 is collected; the join is not built) |
| Processes accessing sensitive system resources | Not possible. Needs file, registry or handle telemetry, which is not collected (see `docs/TELEMETRY_SOURCES.md`). No contract was added for it |
| Unexpected process trees and privilege changes | Ancestry, role chain and privilege relation are provided as facts. Judging a tree as unexpected needs a baseline |

## 5. Privacy

- Command lines are not read. The contracts, policy and a summariser exist (`None` default; `LengthAndHash` records length and SHA-256 only, never text), but no reader is provided on Windows. Reading another process's command line requires `PROCESS_VM_READ` and reading its memory, which is more invasive than anything else here. The supported alternatives are event 4688 with its separate audit policy (MATTER does not change audit policy) and ETW, both deferred. A hash of a short command line can be guessed offline, which is why the default is `None`.
- File contents are read only to compute a hash, in a bounded stream, and are never stored or logged.
- Network paths are never opened for hashing, so MATTER cannot be made to start an outbound authentication attempt.
- Collected personal data: image paths, user SIDs, publisher names. SIDs are not translated into account names.
- Metadata does not leave the machine. No telemetry is sent anywhere.

## 6. Resource bounds

Every structure has a limit, configurable in `ProcessIntelligenceOptions`, and every loss increments a counter in `ProcessIntelligenceDiagnostics`.

| Structure | Default limit | When exceeded |
|---|---|---|
| Running processes | 20,000 | Not tracked, `DroppedProcessLimit` |
| Exited history | 5,000 and 1 hour | Oldest evicted, `ExitedEvicted` |
| Children per process | 256 | Link dropped, `DroppedChildLinks` |
| Waiting children | 2,048 | Oldest evicted |
| Exit-before-start list | 1,024 | Oldest evicted |
| Image conflicts per process | 4 | Counted, not stored |
| Ancestry walk | 64 | `DepthLimit` |
| Enrichment queue | 512 | Refused, counted, status `Dropped` |
| Hash cache | 2,048 entries | Oldest evicted |
| File size hashed | 256 MiB | `Skipped` |

Process creation is not blocked at any point. Collection is by snapshot diff, which does not sit on the creation path. Enrichment is queued without blocking and executed on a thread-pool thread by a single worker. Under ingest pressure of 0.8 or more the worker skips hashing and signature reading and says so in the result.

## 7. Diagnostics

`ProcessIntelligenceDiagnostics` exposes table size, waiting and pending counts, events applied, duplicates, inferred exits, exits before start, parent resolution outcomes, late links, image conflicts, evictions and drops. The enrichment collector exposes requested, refused, completed and completed-without-file-content counts. Enrichment health is also visible through the supervisor and the gap events of the telemetry pipeline.

## 8. Known limitations

- The snapshot collector never sees processes that start and exit between two polls; their metadata and relationships are absent. Process-creation ETW or event 4688 would close this and is deferred.
- Exit times from snapshot sources are when the exit was noticed, not when it happened. A parent that exited shortly before a child's start may be linked if the exit was noticed late.
- Enrichment happens after the start is observed, so very short-lived processes often report `ProcessExited`. This is recorded honestly.
- The file hash is of the file on disk and can differ from the running image.
- Windows-specific code (`WindowsProcessInspector`, `EmbeddedSignatureReader`) compiled but not executed during development, and its integration tests first run on Windows CI.
- Restart behaviour: the engine's in-memory table is lost on restart. The telemetry store keeps the events, but this milestone does not replay them into the engine. After a restart the baseline poll re-learns running processes; history of exited processes before the restart is not rebuilt.
- Role and location lists need maintenance and will produce legitimate matches. The tags are facts, not judgements.
- Behaviour under an unprivileged account (many `AccessDenied` results) has not been tested.
