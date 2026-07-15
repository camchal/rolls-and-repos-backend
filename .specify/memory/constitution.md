# Project Constitution — "Rolls & Repos"

> A GitHub profile → D&D character sheet generator.
> This constitution defines the non-negotiable principles that govern every
> spec, plan, and line of code in this project. When a decision is unclear,
> these principles win. Amending the constitution requires an explicit
> versioned change (see *Governance*).

**Version:** 1.0.0
**Ratified:** 2026-07-15
**Applies to:** all specs, plans, tasks, and implementation in this repository.

---

## Core Principles

### I. Spec-First & Traceable (NON-NEGOTIABLE)
No implementation begins without an approved spec. Every functional
requirement carries a stable ID (e.g. `FR-012`). Every unit of code and every
test traces back to at least one requirement ID. If code exists that no
requirement justifies, either the code is wrong or the spec is incomplete —
resolve it, don't ignore it.

### II. Public Data Only & Privacy-Respecting
The product consumes **only publicly available GitHub data**. It never asks a
subject for credentials and never accesses private repositories,
non-public email, or any scope-gated resource belonging to the subject.
- A GitHub token, if used, authenticates *the service* (for rate limits), not
  the subject being rendered.
- No subject data is persisted beyond a short-lived performance cache with a
  defined TTL.
- Any person must be able to request that their profile not be rendered.

### III. Deterministic & Reproducible
The same profile snapshot must always produce the same character. All apparent
"dice rolls" are pseudo-random values **seeded from stable profile data** (e.g.
the account's numeric id), never from wall-clock time or unseeded randomness.
Given identical input data, output is byte-for-byte identical. This makes the
mapping testable and the results explainable.

### IV. Fair & Kind by Design
Every valid profile yields a valid, dignified character — including brand-new
accounts, accounts with zero stars, and accounts with little activity. Low
metrics produce a *low-level* character (a legitimate Level 1 adventurer), never
an error, an insult, or a "you are bad at coding" message. The product
celebrates; it does not shame.

### V. Transparent & Explainable Mapping
For any generated stat, the product can explain *why*: which GitHub metric drove
it and roughly how. A user should never feel a number was pulled from nowhere.
Derivation rules live in the spec in human-readable form before they live in
code.

### VI. Testable Rules via Pure Functions
All derivation logic (metric → ability score → class → level) is expressed as
**pure functions**: input data in, character out, no side effects. Every rule is
covered by fixture-based ("golden profile") tests so that changes to the mapping
are caught and reviewed deliberately.

---

## Constraints & Standards

- **Accessibility:** the rendered character sheet meets WCAG 2.1 AA (color
  contrast, keyboard navigation, alt text for generated imagery).
- **Graceful degradation:** GitHub API failures, rate limits, and missing
  fields never crash the product; they degrade to a clearly-communicated
  partial or cached result.
- **Rate-limit citizenship:** the product respects GitHub's documented rate
  limits and caches aggressively to avoid abuse.
- **No vendor lock-in in the spec:** specs describe behavior, not technology.
  Technology choices live in `plan.md`, downstream of the spec.

## Development Workflow (Spec Kit flow)

1. **Constitution** (this doc) — principles. Rarely changes.
2. **`spec.md`** — WHAT and WHY. No tech. Numbered requirements + acceptance.
3. **`plan.md`** — HOW. Architecture, stack, data flow. Must cite the spec.
4. **`tasks.md`** — ordered, testable work items derived from the plan.
5. **Implementation** — code that satisfies tasks; tests trace to requirements.

Each phase is reviewed against this constitution before the next begins. A
phase that violates a principle is blocked until the conflict is resolved or the
constitution is formally amended.

## Governance

- This constitution supersedes ad-hoc preferences and convenience.
- Amendments require: a written rationale, a version bump (semantic), and a note
  in the change log below.
- Reviews (of specs, plans, PRs) must confirm compliance with these principles.
  "It's easier this way" is not a sufficient reason to violate a principle.

### Change Log
- **1.0.0** (2026-07-15) — Initial ratification.
