# ADR-0017: Desktop UI: Avalonia

- Status: Proposed
- Date: 2026-12-09

## Context

The desktop UI must be modern, testable and portable to future platforms.

## Decision

Use Avalonia 12.x (latest observed stable 12.2.1, 1 Dec 2026), which targets .NET 8 and .NET 10, is MIT licensed, and supports Windows 11 as a Tier 1 platform on build 26100 and later per its documentation. The UI is a pure IPC client with no privileged code, and never blocks the UI thread on service calls. UI work starts only after the IPC contract exists, so the UI cannot show unimplemented capability.

## Alternatives considered

WinUI 3 (Windows-only, tighter OS coupling); WPF (Windows-only, legacy); MAUI (desktop story weaker for Linux).

## Consequences and risks

Avalonia major version 12 removed .NET Framework and .NET Standard support (irrelevant here) and has breaking changes from 11; pin versions and track patch releases.
