# ADR-0009: AMSI integration

- Status: Proposed
- Date: 2026-12-09

## Context

Script and macro content is invisible to file scanning once deobfuscated in memory.

## Decision

AMSI providers are COM DLLs loaded into host processes (for example PowerShell). A managed in-process provider inside every host is undesirable. The plan is a minimal native provider shim that forwards bounded buffers to the service over IPC with a strict timeout and fail-open to the host application. Whether a native shim is acceptable under the project's C# core-language constraint is an open question; until it is resolved, AMSI content scanning remains Researching and script visibility relies on ETW (BEH-005).

## Alternatives considered

Managed COM provider in-process (CLR loaded into arbitrary hosts, fragile); ETW script-block logging only (no pre-execution verdict).

## Consequences and risks

A buggy provider can crash or slow every script host; it must be tiny, signed and heavily tested.
