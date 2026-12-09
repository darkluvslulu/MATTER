# ADR-0018: Runtime and language: .NET 10 LTS, C# 14

- Status: Accepted
- Date: 2026-12-09

## Context

A stable, supported runtime is needed for a long-lived security product.

## Decision

Target net10.0 (LTS, released 11 Nov 2025, supported until 14 Nov 2028 per Microsoft). The repository pins SDK 10.0.100 with rollForward latestFeature in global.json. Windows-specific projects will target net10.0-windows when they appear. .NET 11 (STS) is out and is not adopted; revisit after the next LTS decision.

## Alternatives considered

Native C++/Rust core (better for kernel-adjacent work, conflicts with the stated C# direction); .NET 11 STS (shorter support).

## Consequences and risks

Native AOT and trimming are not assumed and will be evaluated per executable. Security patches must be tracked monthly.
