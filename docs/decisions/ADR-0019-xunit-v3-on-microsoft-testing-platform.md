# ADR-0019: Testing stack: xunit.v3 on Microsoft.Testing.Platform

- Status: Accepted
- Date: 2026-12-09

## Context

The test framework must work with the .NET 10 SDK.

## Decision

Use xunit.v3 (4.0.4 at time of writing) with the Microsoft.Testing.Platform runner. The .NET 10 SDK no longer supports the VSTest target for MTP projects, so global.json sets the test runner to Microsoft.Testing.Platform and test projects are executables. Microsoft.NET.Test.Sdk is not used. Separate test projects per discipline are created when the first real test of that kind exists (see TESTING_STRATEGY.md).

## Alternatives considered

NUnit/MSTest (acceptable, no strong reason to switch); xunit v2 (older).

## Consequences and risks

Test projects are executables; CI uses dotnet test with the solution file.
