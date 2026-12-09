# ADR-0011: Detection rule format: Sigma subset plus native rules

- Status: Proposed
- Date: 2026-12-09

## Context

Behavioural detections need a reviewable, portable rule language.

## Decision

Support a strict subset of Sigma for process, file, registry and network events, parsed by a bounded in-house parser into compiled predicates, plus native MATTER rules for features that Sigma cannot express. The supported subset and mapping to MATTER event kinds will be documented. Rule files are untrusted input and are fuzzed.

## Alternatives considered

Fully custom DSL (no community content); full Sigma including regex backends (larger attack surface); code-based rules only (no review/sharing).

## Consequences and risks

Sigma rules in the wild assume log schemas that differ from MATTER events; field mapping must be explicit and tested.
