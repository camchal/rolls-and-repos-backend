# Feature Spec: Core Character Sheet

**Feature branch:** `001-core-character-sheet`
**Status:** Draft
**Created:** 2026-07-15
**Governing constitution:** v1.0.0

> This spec defines WHAT the product does and WHY. It contains no technology
> choices (no frameworks, libraries, or hosting) - those belong in `plan.md`.
> Open questions are flagged inline with `[NEEDS CLARIFICATION: ...]` and must
> be resolved before this spec is approved for planning.

---

## 1. Summary

A web application that transforms a **public GitHub profile** into a
**Dungeons & Dragons character sheet**. A visitor enters a GitHub username; the
product fetches that account's public activity, derives six D&D ability scores,
assigns a class and a character level, and renders a shareable character sheet.

The novelty and the hard part is the **derivation logic** - turning developer
behavior into believable fantasy stats - so that logic is specified here in
full, before any code.

## 2. Goals & Non-Goals

### Goals
- Turn any public GitHub username into a complete Core character sheet in one
  step.
- Make the derivation **fair, deterministic, and explainable** (per constitution
  III, IV, V).
- Produce a result that is fun and shareable.

### Non-Goals (this feature)
- Full character sheets (race, subclass, spell lists, proficiencies) - see
  §9 Future Phases.
- Comparing or ranking two users against each other.
- Authenticating the subject or reading any private data.
- Persisting user history or accounts.

## 3. Users & Primary Scenario

**Primary user:** a developer who wants to see and share their "developer
character."

**Primary scenario (happy path):**
1. User opens the app and enters a GitHub username.
2. The app fetches the account's public data.
3. The app renders a character sheet showing: the six ability scores, the
   assigned class, the character level, and a short explanation of what drove
   each score.
4. The user can share the result (e.g. via a link or image).

## 4. User Scenarios & Acceptance Criteria

> Written as Given/When/Then so each maps directly to a test.

**US-1 - Generate a sheet for an active account**
- **Given** a valid username for an active public account,
- **When** the user submits it,
- **Then** the app displays six ability scores (each 3–20), one class, and a
  character level (1–20), plus a one-line explanation per ability score.

**US-2 - Brand-new / low-activity account (fairness)**
- **Given** a valid username with little or no public activity,
- **When** the user submits it,
- **Then** the app displays a valid Level 1 character with low-but-valid scores
  and **no error or negative messaging** (constitution IV).

**US-3 - Nonexistent username**
- **Given** a username that does not exist on GitHub,
- **When** the user submits it,
- **Then** the app shows a clear, friendly "no such user" message and no
  character sheet.

**US-4 - Determinism**
- **Given** the same profile snapshot,
- **When** the sheet is generated twice,
- **Then** the two character sheets are identical (constitution III).

**US-5 - Rate limit / API unavailable**
- **Given** the GitHub API returns a rate-limit or server error,
- **When** the user submits a username,
- **Then** the app returns a cached result if available, otherwise a friendly
  "try again shortly" message - never a crash (constitution constraints).

**US-6 - Explainability**
- **Given** a generated character sheet,
- **When** the user inspects any ability score,
- **Then** the app shows which GitHub metric(s) drove that score
  (constitution V).

## 5. Source Data (inputs)

All fields are public GitHub data. This is the complete set the Core feature is
permitted to read.

| Ref | Field | Source |
|-----|-------|--------|
| D-1 | Account age | `user.created_at` |
| D-2 | Public repo count | `user.public_repos` |
| D-3 | Followers count | `user.followers` |
| D-4 | Total stars earned | sum of `stargazers_count` across owned, non-fork repos |
| D-5 | Distinct languages used | unique primary languages across owned repos |
| D-6 | Total contributions (last 12 mo.) | contribution calendar total |
| D-7 | Longest contribution streak | derived from contribution calendar |
| D-8 | Pull requests opened | contribution counts |
| D-9 | Code reviews + issues | contribution counts |

> `[NEEDS CLARIFICATION: contribution-calendar totals (D-6..D-9) require the
> GraphQL API and a service token; confirm this is acceptable for the class
> deliverable, or fall back to REST-only signals (events + repos).]`

## 6. Ability Score Derivation (functional requirements)

Each of the six D&D abilities is driven by **one primary metric** so scores stay
non-overlapping and explainable.

| Ability | Fantasy meaning | Primary GitHub metric | Rationale |
|---------|-----------------|-----------------------|-----------|
| **STR** - Strength | Raw output / force | Total contributions, last 12 mo. (D-6) | Sheer volume of work shipped |
| **DEX** - Dexterity | Agility / versatility | Distinct languages used (D-5) | Nimble across many tools |
| **CON** - Constitution | Endurance / staying power | Account age (D-1) + longest streak (D-7) | Long-haul consistency |
| **INT** - Intelligence | Knowledge / mastery | Total stars earned (D-4) | Peer recognition of quality |
| **WIS** - Wisdom | Judgment / collaboration | PRs (D-8) + reviews & issues (D-9) | Thoughtful engagement with others' work |
| **CHA** - Charisma | Influence / presence | Followers (D-3) | Social pull in the community |

- **FR-001** The system SHALL compute exactly six ability scores: STR, DEX, CON,
  INT, WIS, CHA.
- **FR-002** Each ability score SHALL be an integer in the inclusive range
  **3–20**.
- **FR-003** Each ability score SHALL be derived from the primary metric(s) named
  in the table above, and no others.
- **FR-004** The system SHALL map an unbounded, power-law-distributed raw metric
  onto the 3–20 range using a **logarithmic normalization** so that typical
  developers land in a satisfying mid-range and only exceptional accounts reach
  17–20.

### Normalization function (proposed)

For a raw metric value `v` and a per-metric ceiling `Cmax` (the value that maps
to the top of the curve):

```
f(v)     = log10(1 + v) / log10(1 + Cmax)
score(v) = clamp( round( 3 + 17 * f(v) ), 3, 20 )
```

- `v = 0` → score `3` (a valid, humble floor - never an error, per constitution
  IV).
- `v = Cmax` → score `20`.
- Where an ability blends two metrics (CON), each metric is normalized
  independently and the results are averaged (then re-clamped).

- **FR-005** `Cmax` per metric SHALL be a documented, version-controlled constant.
  `[NEEDS CLARIFICATION: calibrate each Cmax from a sample of ≥100 real public
  profiles so the median developer lands near a score of 11. Until calibrated,
  use placeholder ceilings and mark results "uncalibrated".]`

## 7. Class Assignment (functional requirements)

The Core feature maps the **highest ability score** to one of six signature
classes, one per ability.

| Highest ability | Class | Flavor |
|-----------------|-------|--------|
| STR | **Fighter** | Relentless shipper of code |
| DEX | **Rogue** | Polyglot generalist, quick and adaptable |
| CON | **Barbarian** | Unbreakable long-haul contributor |
| INT | **Wizard** | Scholar whose work is widely studied (starred) |
| WIS | **Cleric** | Community mentor - reviews, triage, guidance |
| CHA | **Bard** | Beloved, widely-followed presence |

- **FR-006** The system SHALL assign exactly one class per character.
- **FR-007** The class SHALL be the class corresponding to the character's single
  highest ability score.
- **FR-008** Ties SHALL be broken by a fixed priority order:
  `INT > WIS > DEX > CHA > CON > STR`.
  `[NEEDS CLARIFICATION: confirm this tie-break order feels right, or replace
  with a behavioral tiebreak using a secondary metric.]`

## 8. Character Level (functional requirements)

- **FR-009** The system SHALL assign a character level in the inclusive range
  **1–20**.
- **FR-010** Level SHALL be derived from a composite "experience" signal:
  account age (D-1) + total contributions (D-6), using the same logarithmic
  normalization as ability scores (floor of 1, not 3).
  `[NEEDS CLARIFICATION: confirm the two inputs and their relative weight.]`
- **FR-011** A brand-new or inactive account SHALL yield **Level 1** (never 0,
  never an error) - the fair floor from constitution IV.

## 9. Future Phases (explicitly out of scope for Core)

Documented here to keep the Core scope boundary crisp. Not requirements yet.

- **Race** derived from account tenure / primary ecosystem.
- **Subclass** derived from the character's second-highest ability.
- **Multiclassing** for well-rounded profiles (multiple high abilities).
- **Signature spells / abilities** from the user's top languages and repos.
- **Proficiencies & skills** from finer-grained activity.
- **Alignment** from behavioral signals (e.g. issues opened vs. closed).
- Additional classes beyond the core six (Paladin, Ranger, Druid, Monk,
  Sorcerer, Warlock).
- **Procedural character portrait** - a unique image per result, generated
  deterministically from the account id (the Look layer, ADR-0011). An early
  prototype exists (`pixel-dnd`, a JS sprite generator). Open decision when built:
  browser-side (canvas, frontend) vs server-side (PNG, backend) - leaning
  browser-side. Must remain deterministic (same profile → same portrait).

## 10. Key Entities

- **Profile Snapshot** - the immutable set of source-data fields (§5) captured
  at one point in time. Determinism (US-4) is defined relative to a snapshot.
- **Ability Score** - one of six named integers, 3–20, each with a derivation
  explanation.
- **Character Sheet** - the aggregate: six ability scores + class + level +
  per-score explanations + the subject's display name/avatar.

## 11. Review & Acceptance Checklist

- [ ] No technology choices appear in this spec (they belong in `plan.md`).
- [ ] Every functional requirement has a unique, stable ID.
- [ ] Every user scenario (§4) is expressed testably (Given/When/Then).
- [ ] All `[NEEDS CLARIFICATION]` markers are resolved.
- [ ] The mapping (§6–§8) satisfies constitution principles III (deterministic),
      IV (fair), and V (explainable).
- [ ] Non-goals (§2) and future phases (§9) are agreed, keeping scope tight.

## 12. Open Questions (rollup)

1. Are GraphQL contribution metrics (D-6..D-9) in scope, or REST-only? (§5)
2. How will `Cmax` ceilings be calibrated, and against what sample? (FR-005)
3. Is the class tie-break order correct, or should it be behavioral? (FR-008)
4. What exactly feeds character level and in what proportion? (FR-010)
