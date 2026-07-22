# CLAUDE.md - Rolls & Repos

Project context for Claude Code. Read this first.

## What this is
A web app that turns a **public GitHub profile** into a **D&D character sheet**
(six ability scores + class + level), derived transparently from public GitHub
activity. Built spec-first: the spec is the source of truth; code is downstream.

## Method: Spec-Driven Development (GitHub Spec Kit)
Flow: `constitution → spec → plan → tasks → implement`. Do not start a phase
until the prior one passes review against the constitution.

## Document map
| Doc | Purpose |
|---|---|
| `.specify/memory/constitution.md` | Non-negotiable principles. Rarely changes. |
| `specs/001-core-character-sheet/spec.md` | WHAT/WHY. No tech. Numbered requirements. |
| `requirements.md` | Consolidated, traceable requirement list (FR/NFR/DR). |
| `plan.md` | HOW: stack, structure, decisions, traceability. |
| `architecture.md` | Durable system architecture: layers, dependency rule, "which layer?" guide. |
| `docs/adr/` | Decisions register + ADRs (rationale for every boundary-shaping choice). |
| `security.md` | Living threat model + SEC-nnn control register (§7a), revisited each pass. |
| `tasks.md` | Ordered, phased build plan; every task cites its FR/NFR/DR/ADR/SEC IDs. |
| `loadtest/README.md` | Docker-based abuse/bot-attack load simulation. Runs the real API image against a mock GitHub (never hits real GitHub) and renders a visual report; proves the rate-limit + budget-guard controls (SEC-003). |

## Explicitly rejected (do not add)
MediatR · AutoMapper · OneOf/LanguageExt · Redis · StrawberryShake · API
versioning · OAuth/user login · GitHub App auth · CAPTCHA/WAF. Rationale in
`docs/adr/`. The app has **no end-user authentication** - it is anonymous.

## Current status
Implementation COMPLETE and green in both repos. Constitution (v1.0.0), spec,
requirements, plan, architecture, and tasks are all done. The .NET 10 Clean
Architecture backend and the React+TS frontend are built, tested, containerized
for Cloud Run, load-tested, and security-hardened (security.md Pass 5). Empirical
`Cmax` calibration is done (v2-firehose; see `scripts/calibrate/`). Not yet
deployed - the go-live runbook is `DEPLOYMENT.md`.

## Rules that govern all work
- **Spec-first & traceable:** no code without an approved requirement; every test
  cites a requirement ID (FR/NFR/DR).
- **Public data only:** no subject credentials; token authenticates the service
  and never reaches the client.
- **Deterministic:** same profile → identical character; randomness seeded from
  the account's numeric id, never wall-clock.
- **Fair:** low activity → valid Level 1 character, never an error or insult.
- **Explainable:** every stat can name the metric that drove it.
- **Pure functions + golden-fixture tests** for all derivation logic.
- **Specs contain no technology choices** - those live in `plan.md`.

## Key technical facts
- Data source: GitHub **GraphQL** API, authenticated (unauth GraphQL is rejected).
- One query per uncached lookup (rarely two: a hyper-active account that trips GitHub's `RESOURCE_LIMITS_EXCEEDED` gets one budgeted reduced-query fallback - ADR-0013/DR-005); 12-month contribution window (GraphQL hard limit).
- Rate limits: 5,000 pts/hr primary; secondary ≤100 concurrent / ≤2,000 pts/min;
  honor `Retry-After`. Cache aggressively.
- INT = stars summed over top-100 starred repos (documented cap).

## Resuming / executing the build
- **Source of truth is the docs, not chat history.** The phased build in `tasks.md` is complete; for new work, read `tasks.md` + this file and keep the same spec-first, ID-traceable flow. To deploy, follow `DEPLOYMENT.md`.
- Cite task IDs in commits/PRs and test traits (e.g. `[Trait("task","DOM-8")]`); a task is done only when its "done when" is verified by the matching `QA-`/`SEC-T-` test.
- **Env notes:** `gh` CLI is at `C:\Program Files\GitHub CLI\gh.exe` (not on PATH; authed as `camchal`). Git identity is set per-repo (Cameron Chalupa). Bash tool = Git Bash; use `MSYS_NO_PATHCONV=1` for `gh api /repos/...` calls.
- **Frontend code lives in the separate `rolls-and-repos-frontend` repo** (a sibling dir); all specs/docs stay here in the backend repo.

## Working style
- Be concise. Lead with the action; keep substance in the files.
