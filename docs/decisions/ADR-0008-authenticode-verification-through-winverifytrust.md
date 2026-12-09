# ADR-0008: Authenticode verification through WinVerifyTrust

- Status: Proposed
- Date: 2026-12-09

## Context

Publisher trust and tamper detection for PE files.

## Decision

Use WinVerifyTrust (embedded and catalog signatures) through P/Invoke generated with Microsoft.Windows.CsWin32 if it meets dependency policy, otherwise hand-written declarations. Revocation checking is asynchronous with explicit outcomes (valid, invalid, unknown-revocation, unsigned). Unsigned or unknown is never treated as trusted. Verification results are cached by file identity plus hash.

## Alternatives considered

Managed X509 chain building only (does not validate PE hash binding); third-party signature libraries (extra parsing surface).

## Consequences and risks

Revocation checks need network; offline behaviour must degrade to Unknown, not Valid.
