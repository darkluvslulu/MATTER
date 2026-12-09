# ADR-0002: Licence: Apache-2.0

- Status: Accepted
- Date: 2026-12-09

## Context

The brief asks to evaluate Apache-2.0 as the preferred initial licence and document dependency licensing requirements.

## Decision

Adopt Apache License 2.0. It provides an explicit patent grant and patent-retaliation clause, is permissive for downstream and commercial use, and is compatible with MIT, BSD-2/3 and ISC dependencies. Dependencies under GPL, AGPL or SSPL must not be linked or bundled. LGPL components require a documented exception ADR (dynamic linking and replaceability). Contributions are accepted under Apache-2.0 per section 5 of the licence; a DCO sign-off is required (see CONTRIBUTING.md). Detection content (rules, signatures) must carry a licence compatible with redistribution; GPL-licensed signature sets (for example ClamAV databases) are not bundled.

## Alternatives considered

MIT (no patent grant); MPL-2.0 (file-level copyleft, more friction for adopters); GPL-3.0 (blocks reuse by permissive projects and complicates native-library redistribution); AGPL (unsuitable for endpoint software).

## Consequences and risks

Apache-2.0 requires a NOTICE file and preserving attribution. Automated licence audit is part of DEPENDENCY_POLICY.md. Counsel review is advisable before any commercial offering; this ADR is engineering guidance, not legal advice.
