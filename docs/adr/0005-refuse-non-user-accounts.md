# ADR-0005: Refuse Organization and bot accounts kindly

**Status:** Accepted - 2026-07-15

## Context
A valid GitHub login may be an Organization or bot. Orgs have no
`contributionsCollection`, no streak, and different follower semantics - the
STR/CON/WIS metrics are structurally absent, not zero.

## Decision
Detect the account type. For non-User accounts, return a friendly "personal
profiles only" outcome (the same UX path as not-found), not a fabricated sheet.

## Consequences
- We never present a misleading Level 1 "character" built from absent data.
- Honest and correct; keeps the fairness floor (FR-003) meaningful for real
  people rather than papering over missing structure.

## Alternatives rejected
- Render orgs anyway with zeros: misleading.
- Org-to-"guild" mapping: a nice Future Phase idea, out of scope for Core.
