# CLAUDE.md — Rolls & Repos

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
| `security.md` | Living threat model (OWASP + React + .NET + deps), revisited each pass. |
| `tasks.md` | Ordered work items. **Not yet written.** |

## Explicitly rejected (do not add)
MediatR · AutoMapper · OneOf/LanguageExt · Redis · StrawberryShake · API
versioning · OAuth/user login · GitHub App auth · CAPTCHA/WAF. Rationale in
`docs/adr/`. The app has **no end-user authentication** — it is anonymous.

## Current status
Constitution ratified (v1.0.0); spec + requirements drafted (only open item:
empirical `Cmax` calibration); plan + architecture drafted. Stack locked:
React+TS frontend, .NET 10 Clean Architecture backend, minimal APIs.
**Next phase: `tasks.md`.**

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
- **Specs contain no technology choices** — those live in `plan.md`.

## Key technical facts
- Data source: GitHub **GraphQL** API, authenticated (unauth GraphQL is rejected).
- One query per uncached lookup; 12-month contribution window (GraphQL hard limit).
- Rate limits: 5,000 pts/hr primary; secondary ≤100 concurrent / ≤2,000 pts/min;
  honor `Retry-After`. Cache aggressively.
- INT = stars summed over top-100 starred repos (documented cap).

## Working style
- Be concise. Lead with the action; keep substance in the files.
