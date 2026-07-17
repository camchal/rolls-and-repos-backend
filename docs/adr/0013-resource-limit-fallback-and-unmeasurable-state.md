# ADR-0013: Resource-limit fallback + the "unmeasurable" ability state

**Status:** Accepted — 2026-07-17 · Reviewed by the architecture council (Clean-Architecture, Security, Domain seats).

## Context
GitHub's GraphQL API rejects our profile query for hyper-active accounts (e.g.
`bagder`/curl, `mitchellh`/ghostty) with **HTTP 200 + `errors:[RESOURCE_LIMITS_EXCEEDED]`
and null data** — it prices the query before executing and refuses the whole thing.
The expensive fields are `contributionsCollection`'s engagement totals (PRs/reviews/
issues → WIS) and the daily contribution calendar (streak → CON); every other field
(identity, followers, top-100 stars, contribution total, account age) succeeds for
everyone. The old mapper turned any `errors[]` into `Unavailable` → a **permanent
condition mis-served as a retryable 503**, so these famous profiles never rendered.

## Decision
Two coordinated patterns:

**A — In-adapter reduced-query fallback (Infrastructure).** On exactly a
`RESOURCE_LIMITS_EXCEEDED` whole-query rejection, `GitHubGraphQlClient` transparently
issues **one** reduced query (a separate constant embedded document dropping the
engagement totals + daily calendar) and maps a still-valid snapshot. The
`IGitHubProfileProvider` port (login → outcome) is unchanged; the fallback is an
adapter-internal mechanism. The second call **reserves its own budget slot** (SEC-003)
and can **never itself trigger a further fallback** (terminal, fail-closed). The
12-month window (DR-003) is passed as explicit `from`/`to` variables computed once from
the injected clock (ADR-0006), keeping the Domain time-free.

**B — "Unmeasurable" as a first-class derivation state (Domain → wire).** A boolean
`EngagementUnmeasurable` on `ProfileSnapshot` (authoritative — the calculator ignores
the engagement fields when set) drives two effects: **WIS becomes unmeasurable**
(FR-017) — excluded from class/rank contention (FR-024), a safe floor sentinel value,
rendered ∞ by the frontend; and **CON becomes partial** (FR-018) — derived from account
age alone, never a phantom-zero streak, still a real score that competes normally.
`AbilityScoreDto` gains additive booleans `unmeasurable`/`partial`; the backend emits no
∞/name/colour (ADR-0011). No `CalibrationVersion`/`RankVersion` bump and no OpenAPI v2:
constants and tables are unchanged, existing sheets are byte-identical, and the contract
change is additive-only.

## Consequences
- Famous, hyper-active profiles render fully instead of a misleading retry-503. Only
  WIS + the CON streak-term degrade; STR, INT, DEX, CHA, CON-age, class, level and rank
  stay exact, so two different mega-accounts remain distinguishable (FR-024).
- "∞ / beyond measure" is honest (they are literally beyond GitHub's count) and
  celebratory, not a false "0 pull requests" that would insult a prolific maintainer
  (Constitution IV).
- The fallback is at most one extra outbound call, budget-accounted and cached (30 min),
  so the A04 shared-token-DoS ceiling still holds; a rising fallback rate is logged
  (login **hash** only) as its leading indicator.
- Determinism stays snapshot-relative (FR-041): the flag is part of the snapshot, so a
  degraded and a full snapshot are two deterministic inputs; the 30-min cache smooths a
  borderline account flipping between them.

## Alternatives rejected
- **Treat missing engagement as 0:** simplest, but renders "0 pull requests" for prolific
  maintainers — false and insulting (Constitution IV).
- **Hard "too large" error:** violates the fairness floor (Const. IV — never an error).
- **`MetricValue = Known | Unmeasurable` value object:** cleaner typing, but serializes as
  a JSON object — breaking the numeric-only golden-fixture PII guard (NFR-006) — and the
  repo has explicitly rejected OneOf-style unions. A boolean flag with an authoritative
  calculator + tests gives the same safety with a far smaller blast radius.
- **Split into multiple always-on queries:** more outbound calls for everyone, and the
  engagement totals still fail alone for the most extreme accounts — so it doesn't even
  solve the problem.
