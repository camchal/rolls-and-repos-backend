# Requirements - Rolls & Repos (Core Character Sheet)

**Status:** Draft · **Constitution:** v1.0.0 · **Source spec:** `specs/001-core-character-sheet/spec.md`

Consolidated, numbered requirements. IDs are stable and traceable: every task
and test must cite one. `FR` = functional, `NFR` = non-functional, `DR` = data.

---

## Functional Requirements

### Input & lookup
- **FR-001** The system SHALL accept a GitHub username and generate a character sheet from that account's public data.
- **FR-002** For a nonexistent username, the system SHALL show a clear "no such user" message and no sheet.
- **FR-003** For a valid but low/zero-activity account, the system SHALL produce a valid Level 1 character with no error or negative messaging.
- **FR-004** The system SHALL validate the username against GitHub's grammar (`^[a-zA-Z0-9-]{1,39}$`) at the API edge and reject non-matching input with 400 before any upstream call. (ADR default)
- **FR-005** For an Organization or bot account, the system SHALL return a friendly "personal profiles only" outcome, not a fabricated sheet. (ADR-0005)
- **FR-006** The system SHALL resolve the typed login to GitHub's immutable numeric account id and use that id as the canonical identity for caching, the determinism seed, and the opt-out blocklist. (ADR-0003)

### Ability scores
- **FR-010** The system SHALL compute six ability scores: STR, DEX, CON, INT, WIS, CHA.
- **FR-011** Each score SHALL be an integer in the inclusive range 3–20.
- **FR-012** Each score SHALL derive from its assigned primary metric only:
  | Score | Metric |
  |---|---|
  | STR | contributions, last 12 mo. |
  | DEX | count of distinct primary languages |
  | CON | account age + longest contribution streak (averaged) |
  | INT | total stars across the top 100 starred owned repos |
  | WIS | PRs + reviews + issues, last 12 mo. |
  | CHA | followers |
- **FR-013** Scores SHALL use logarithmic normalization: `score = clamp(round(3 + 17 * (log10(1+v) / log10(1+Cmax))), 3, 20)`, so `v=0`→3 and `v=Cmax`→20.
- **FR-013a** Rounding SHALL use `MidpointRounding.AwayFromZero`, stated once in the `Normalizer`. (ADR default)
- **FR-013b** Where a score blends two metrics (CON), the continuous `f(v)` values SHALL be blended first and rounded **once** at the end - never averaging two already-rounded scores. The same rule governs Level (FR-022). (ADR default)
- **FR-013c** Each metric SHALL have an enumerated empty-value rule: a `null`/absent metric maps to `0`, which yields the documented floor. Each rule SHALL have a golden fixture. (ADR default)
- **FR-013d** Each score SHALL be monotonic non-decreasing in its driving metric (more never lowers a score); this SHALL be asserted by a property-based test. (ADR default)
- **FR-014** Each `Cmax` SHALL be a documented, version-controlled constant, calibrated from a sample of real **active developers**. Calibration is anchored for **spread, not a flat median** (GitHub metrics are heavy-tailed, so a single log-`Cmax` curve cannot deliver both a flat "median ≈ 11" and useful spread): each *unbounded* ceiling is set so the sample's **95th percentile scores ~19**, keeping 95% of devs below 19 so standouts differentiate the character; inactive accounts still get the dignified Level-1 floor (Constitution IV). Two metrics - **account age** and **longest streak** - are physically bounded (GitHub's own age; the 1-year contribution window), so their ceilings are **hard caps**, not percentiles, which keeps every tier reachable. The current set is **`v2-firehose`**, fit from **n=490** developers sampled off the public Events firehose (`scripts/calibrate/calibrate.py`) with bots/orgs/automation filtered out. Any ceiling change is a visible `calibrationVersion` bump (FR-015), never silent drift, and regenerates the golden fixtures (`UPDATE_GOLDEN=1 dotnet test --filter GoldenFixtureRegen`).
- **FR-015** Every character sheet SHALL carry a `calibrationVersion` identifying the constant set that produced it, so a `Cmax` change is a visible version bump, not silent drift. (ADR default)
- **FR-016** Explanation text (FR-030) SHALL be generated in the Domain from a fixed per-ability template using `CultureInfo.InvariantCulture`, so output is locale-independent and fixture-stable. (ADR default)
- **FR-017** When GitHub cannot supply an ability's metric within its per-query resource limit (a hyper-active account, DR-005), the system SHALL render that ability as **unmeasurable** ("beyond measure") rather than a measured zero, with an honest, non-empty explanation (FR-030) - never a "0 pull requests" that misrepresents a prolific maintainer (Constitution IV). The presentation of "beyond measure" (e.g. ∞) is a frontend Look concern; the Domain emits only a boolean flag (ADR-0011). (ADR-0013)
- **FR-018** When only part of a blended ability's metrics is unmeasurable (CON's streak, DR-005), the system SHALL derive that ability from its remaining measured metric(s) alone - never averaging in a phantom zero - and SHALL mark it **partial** and explain the reduced basis. It remains a real 3–20 score that competes normally for class and rank. (ADR-0013)
- **FR-019** When the measured longest streak fills the entire 12-month contribution window (DR-003), its true length runs past what one query can see and is unmeasurable. The system SHALL mark it **eternal**: CON takes the streak at its maximum and the ability is flagged so the frontend can render it as beyond measure. This is an exception overlay only. Every non-eternal streak is scored by the normal calibrated curve, unchanged. (ADR-0013)

### Class & level
- **FR-020** The system SHALL assign exactly one class, equal to the class of the single highest ability score: STR→Fighter, DEX→Rogue, CON→Barbarian, INT→Wizard, WIS→Cleric, CHA→Bard.
- **FR-021** Ties SHALL be broken by the fixed order: `INT > WIS > DEX > CHA > CON > STR`.
- **FR-022** The system SHALL assign a character level 1–20 from an "experience" composite of **70% last-12-mo contributions + 30% account tenure**, log-normalized with a floor of 1.
- **FR-023** A brand-new or inactive account SHALL yield Level 1 (never 0, never an error).
- **FR-024** An **unmeasurable** ability (FR-017) SHALL be excluded from class selection (FR-020/FR-021) and from the overall rank (FR-051): the class-defining ability is the highest **measurable** ability. Because at least five abilities are always measurable, a class always exists - so excluding an unmeasurable WIS keeps two otherwise-different mega-accounts distinguishable by their measurable stats instead of collapsing them into one bucket. (ADR-0013)

### Ranking (tiers)
- **FR-050** The system SHALL assign each ability a `tierIndex` (0…N-1) by bucketing its 3–20 score via a versioned threshold table. (ADR-0011)
- **FR-051** The system SHALL assign an overall character rank equal to the tier of the **highest** ability score - the same ability that determines the class (FR-020). (ADR-0011)
- **FR-052** The Domain SHALL emit only the numeric `tierIndex` and a `rankVersion` - never tier names, colors, or effects. All rank presentation lives in the frontend. (ADR-0011)
- **FR-053** `tierIndex` SHALL be monotonic non-decreasing in the score (a higher score never yields a lower tier); asserted by a property test.
- **FR-054** The lowest tier SHALL remain dignified - no shaming labels (Constitution IV).
- **FR-055** Every sheet SHALL carry a `rankVersion` identifying the threshold table used.
- **FR-056** The number of tiers SHALL be the length of the ordered threshold table (data), changeable without logic changes.
- **FR-057** The frontend SHALL own a single rank-theme map (tierIndex → name, color, gradient, effect) as the sole source of rank UX, so the entire look can change with no backend change.

### Explainability & output
- **FR-030** For each ability score, the system SHALL show which GitHub metric drove it.
- **FR-031** The rendered sheet SHALL display the six scores, the class, the level, and the subject's display name and avatar.
- **FR-032** The system SHALL let the user share the result.

### Reliability
- **FR-040** On GitHub API rate-limit or server error, the system SHALL return a cached result if available, otherwise a friendly retry message - never a crash.
- **FR-041** The same profile snapshot SHALL always produce an identical character (all randomness seeded from the account's stable numeric id).

---

## Non-Functional Requirements

- **NFR-001 Privacy:** Consume only public data. Never request subject credentials or access private resources. (Constitution II)
- **NFR-002 Token handling:** The GitHub token authenticates the service only and SHALL never reach the client. It SHALL be a fine-grained, public-read PAT. (Constitution II; ADR-0008)
- **NFR-003 No persistence:** No subject data stored beyond a 30-min in-memory cache. The rendered sheet is looked up by **normalized (lowercased) login** so warm requests skip GitHub; the determinism seed and opt-out blocklist bind to the **numeric id** (ADR-0003). `SizeLimit` and entry-count caps apply. Rename risk is bounded by the 30-min TTL and FR-004 (ASCII-only logins preclude Unicode cache-key tricks). (Constitution II)
- **NFR-004 Opt-out:** Any person SHALL be able to request their profile not be rendered; the block is enforced server-side, keyed on numeric id. (Constitution IV; ADR-0003)
- **NFR-005 Determinism:** No wall-clock or unseeded randomness in derivation. The Domain SHALL be time-free; Infrastructure pre-computes all time-derived quantities into the snapshot. Core uses NO randomness. (Constitution III; ADR-0006)
- **NFR-006 Testability:** All derivation is pure functions covered by golden-profile fixtures (anonymized, numeric-only, tagged with `calibrationVersion`). (Constitution VI)
- **NFR-007 Accessibility:** Rendered output meets WCAG 2.1 AA.
- **NFR-008 Rate-limit citizenship:** Respect GitHub primary (5,000 pts/hr) and secondary limits (≤100 concurrent, ≤2,000 pts/min); honor `Retry-After`; cache aggressively; Polly retries only 5xx/429, never a 404.
- **NFR-009 No end-user auth:** The app SHALL have no accounts, sessions, or login for visitors or subjects; it is anonymous. (ADR-0002)
- **NFR-010 Endpoint abuse protection:** The public endpoint SHALL enforce a per-IP rate limit plus a global outbound-GitHub-budget guard that degrades to cache-or-503 when near the token budget. (ADR-0007)
- **NFR-011 Transport & CORS:** All traffic over HTTPS with HSTS; CORS restricted to an explicit config-driven origin allowlist, no credentials.
- **NFR-012 Observability:** Structured logs of operational fields only (never username cleartext or payloads); expose a `/health` endpoint.
- **NFR-013 Architecture integrity:** The dependency rule SHALL be asserted by an automated architecture test. (ADR-0009)

---

## Data Requirements

- **DR-001** All source data SHALL come from the GitHub **GraphQL** API (`api.github.com/graphql`), authenticated with a service token.
- **DR-002** One GraphQL query per uncached lookup SHALL retrieve: profile + top-100 starred repos (stars, primary language) + `contributionsCollection` (calendar totals, streak, PRs, reviews, issues).
- **DR-003** The contribution window SHALL be the last 12 months (GraphQL hard limit: one year per query).
- **DR-004** INT's star total SHALL be summed over the top 100 starred owned, non-fork repos (documented cap, not silent truncation).
- **DR-005** When the primary query is rejected with GitHub's `RESOURCE_LIMITS_EXCEEDED` (HTTP 200, null data) - a permanent condition for hyper-active accounts, not a transient failure - the system SHALL issue exactly one **reduced** query, dropping the engagement totals (PRs/reviews/issues) and the daily contribution calendar while keeping identity, followers, top-100 stars, the contribution total, and account age. The engagement and streak metrics are then marked unmeasurable (FR-017/FR-018). The reduced query SHALL reserve its own outbound-budget slot (SEC-003) and SHALL never itself trigger a further fallback (terminal). The 12-month window (DR-003) SHALL be passed as explicit `from`/`to` variables computed in Infrastructure (ADR-0006). (ADR-0013)

---

## Security Controls
Security controls are first-class requirements, specified and tracked in
`security.md §7a` as **`SEC-001`…`SEC-026`** (referenced, not duplicated here, to
avoid drift). Build tasks in `tasks.md` cite them alongside `FR`/`NFR`/`DR` IDs.

## Open Items
- `Cmax` calibration (FR-014) - ✅ **`v2-firehose`** fit from n=490 active devs (`scripts/calibrate`); account age + streak set as physically-bounded hard caps. Re-run the sampler periodically to keep the achievement ceilings fresh.
- All prior spec `[NEEDS CLARIFICATION]` markers are now resolved by FR-013/014, FR-021, FR-022, DR-001.
