# ADR-0026: Process metadata enrichment and privacy policy

- Status: Proposed (implemented on a branch; awaiting review)
- Date: 2026-12-09

## Context

Hash, signature, user and integrity context make process identity useful, but gathering them touches other processes and files, can be slow, and can expose personal data. It must never block process creation or run unbounded.

## Decision

1. Enrichment is asynchronous. The engine requests it through a non-blocking scheduler interface; `ProcessEnrichmentCollector` queues requests in a bounded channel (a full queue refuses and counts) and one worker emits `process.enriched` events through the normal telemetry framework. `DropWrite` is not used for the queue because a bounded channel in that mode reports success while discarding the item.
2. Cheap-first. Identity and token data come from one `PROCESS_QUERY_LIMITED_INFORMATION` handle. File reads (hash, signature) are skipped when ingest pressure is at least 0.8, and the result says so.
3. Identity is confirmed before anything is reported: the opened process's creation time must equal the identity's. A mismatch reports `IdentityMismatch` and nothing about the new process.
4. Every metadata group carries a `MetadataState`. Absence is always explained, and the validator rejects data present beside an unavailable state, or a hash, SID, thumbprint or length that is malformed.
5. Command lines are off by default. The contract allows only `None` and `LengthAndHash`; text is never stored. No Windows reader is shipped now because reading another process's command line needs memory read access. The alternatives are event 4688 (audit policy MATTER will not change) and ETW (deferred).
6. File hashing reads only the OS-reported image path, never a UNC or relative path, refuses files above 256 MiB, shares the file with writers, honours cancellation and caches by path, size and write time. The hash is of the file at read time, not the mapped image.
7. Signatures: only the embedded certificate is read, and the contract labels it `EmbeddedUnverified`. `NoEmbeddedSignature` does not mean unsigned (catalog signing). `WinVerifyTrust` verification is deferred, and no trust decision may use publisher data until it exists. `X509Certificate.CreateFromSignedFile` is marked obsolete (SYSLIB0057) with no replacement for signed PE files; the single call carries a documented, narrowly scoped suppression.
8. Windows-specific code lives in `Matter.ProcessIntelligence.Windows`. It requests no debug privilege, never reads another process's memory, and never retries with more privilege. It uses `AllowUnsafeBlocks` and `DisableRuntimeMarshalling` for the same reason as ADR-0024.
9. Behavioural context is descriptive. `RelationshipContext` has no score, severity, verdict or action, and a test enforces that. Role and location lists are category defaults, not indicators of compromise.

## Consequences

- Short-lived processes frequently report `ProcessExited` for metadata. This is shown, not hidden.
- No command line data exists yet, which limits some later analysis.
- Publisher data must not be trusted until signature verification exists.
- No new third-party dependency is added.

## Alternatives considered

Reading the command line from the process environment block (invasive, needs memory read); computing hashes inline at process start (blocks and is unbounded); using `WinVerifyTrust` now (correct, but a larger P/Invoke surface that could not be run in this environment); third-party signature libraries (new dependency and trust).
