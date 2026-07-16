# ADR-0012: The opt-out blocklist is authoritative on the resolved numeric id

**Status:** Accepted — 2026-07-15. Clarifies ADR-0003 and the handler step order
in `plan.md`/`architecture.md`; supersedes the loose "cache keyed by numeric id"
adopted-default note.

## Context
Two firm requirements about the opt-out blocklist appeared to collide:

- **Id-keyed (SEC-025, ADR-0003, NFR-004):** the blocklist matches GitHub's
  immutable **numeric id**, never the login, so a rename cannot evade an opt-out.
- **"Checked first" (plan.md step 1, SEC-T-9):** the blocklist is consulted before
  cache/fetch.

These cannot both hold literally: the numeric id does not exist until the login is
resolved against GitHub (the fetch). You cannot gate on an id you do not yet have.
A parallel inconsistency existed on the **cache key** — NFR-003 keys the rendered
sheet on the normalized login (so warm requests skip GitHub), while an
adopted-default note said "keyed by numeric id" (which would force a fetch just to
compute the key).

## Decision
- **Cache key = normalized (lowercased) login** (NFR-003). Warm requests skip
  GitHub. The **cached DTO carries the numeric id** so a warm hit can still be
  gated.
- **Blocklist key = numeric id** (SEC-025, ADR-0003), checked as the **first
  decision applied to the _resolved_ identity**, authoritative over the cache:
  - **Cold path:** cache miss → fetch → **blocklist(id)** → not-a-person → derive
    → cache.
  - **Warm path:** cache hit → **blocklist(cached id)** → serve.
- "Checked first" is therefore read as *first gate on the resolved identity and
  authoritative even over a warm cache hit* — **not** literally before the fetch.

## Consequences
- A blocked subject is **never served or rendered** on any path; a rename cannot
  evade the opt-out because the id comes from GitHub, not the typed login.
- Checking the cache before the fetch gives FR-040 for free: a cached copy is
  returned before GitHub is ever called.
- A blocked, un-cached id is fetched **once** per 30-min TTL window before being
  refused — an accepted, minor cost at this scale.

## Alternatives rejected
- **Login-keyed blocklist checked before the fetch:** simplest, but not
  rename-proof — directly weakens SEC-025 (HIGH). Rejected.
- **Pre-fetch login fast-path** (refuse known-blocked logins before fetching, on
  top of the authoritative id check): a valid future optimization, but it adds a
  second config surface (blocked logins) the specs do not define and is only
  best-effort (a rename bypasses it). Deferred — it layers behind the same
  `IBlocklist` without changing these semantics, so nothing here precludes it.
