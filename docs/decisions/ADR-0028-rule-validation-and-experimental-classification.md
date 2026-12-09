# ADR-0028: Rule validation and experimental classification

- Status: Proposed (implemented on a branch; awaiting review)
- Date: 2026-12-09

## Context

A rule that has only been tested by its author proves little. MATTER must not imply protection it has not demonstrated (ADR-0014).

## Decision

1. Every rule ships a validation pack with positive, negative and regression cases, expected evidence codes, declared known false positives and known limitations. Registration runs the pack by default and refuses a rule that fails it.
2. A benign corpus is run against every rule. Unexpected alerts fail validation. Declared false positives must really fire, and must name a real corpus scenario.
3. Performance is measured: work units (deterministic) and elapsed time (indicative).
4. Maturity is `Experimental` or `IndependentlyValidated`. The second is refused by the registry until an independent validation process is defined and accepted in a later ADR. Experimental rules carry `.EXP.` in the id and `[EXPERIMENTAL]` in the title, cap confidence at Medium and register disabled.
5. Synthetic telemetry is always labelled with the Synthetic source and has deterministic ids.
6. Corpus size and rule thresholds are placeholders. A passing validation shows conformance to the authors' specification only.

## Consequences

Adding a rule has a fixed evidence burden. The corpus is small and invented, so false positive results carry no statistical weight. Moving a rule out of Experimental needs a future decision and independent evidence, such as recorded telemetry from real, consented hosts or an external review.
