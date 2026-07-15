# ADR-0003: Anchor identity on the GitHub numeric id

**Status:** Accepted — 2026-07-15

## Context
GitHub logins are mutable and reusable (rename, or delete-and-reclaim). The
determinism seed, cache key, and opt-out blocklist all need a stable identity.

## Decision
The visitor types a **login** in the URL, but the backend resolves it to
GitHub's **immutable numeric account id** and uses that id as the canonical
identity for the determinism seed (FR-041) and the opt-out blocklist (NFR-004).

**Cache-key clarification (security Pass 1):** the *rendered-sheet cache* is
looked up by the **normalized login**, not the id — because the id is only known
*after* the GitHub call, so an id-keyed cache could never produce a hit without
first spending the quota it exists to protect. Identity/seed/blocklist stay
id-anchored; the sheet cache is login-keyed. The rename/reclaim window is bounded
by the 30-min TTL, and FR-004 (ASCII-only logins) rules out Unicode/case
normalization cache tricks.

## Consequences
- A rename never serves one person's cached sheet under another's name.
- The opt-out block cannot be evaded by renaming.
- One extra resolution step (login → id), which the same GraphQL response
  already returns — effectively free.

## Alternatives rejected
- Keying on the login string: simpler but unsafe across renames/reclaims.
