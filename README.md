# Rolls & Repos

> Turn a public GitHub profile into a D&D character sheet. Type a username, get six
> ability scores, a class, and a level - each derived transparently from public
> developer activity.

<!-- Optional: a small GIF of the rendered sheet. The frontend repo is the visual showcase. -->

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Clean Architecture](https://img.shields.io/badge/architecture-Clean-2C3E50)
![Cloud Run](https://img.shields.io/badge/deploy-Cloud%20Run-4285F4)
![Spec-Driven](https://img.shields.io/badge/built-spec--driven-6E56CF)

The companion **[rolls-and-repos-frontend](../rolls-and-repos-frontend)** is the React
SPA that renders the sheet. **This repo is the derivation engine and the system of
record** - every requirement, decision, and control lives here.

## The idea

Given a username, the service pulls public GitHub activity and derives a deterministic
character: six ability scores, a class, and a level. Same profile always produces the
same character (randomness is seeded from the account's numeric id, never the clock),
every stat can name the metric that drove it, and a low-activity account yields a valid
Level 1 character rather than an error. Public data only - no end-user login, and the
service token never reaches the client.

## Built spec-driven

The differentiator here is the method, not just the app. This project is built
**spec-first**: the specification is the source of truth and code is a downstream
artifact. Behavior is defined in full - as numbered, testable requirements - before any
implementation. The flow follows the [GitHub Spec Kit](https://github.com/github/spec-kit):

```
constitution  →  spec  →  plan  →  tasks  →  implement
```

1. **Constitution** - the non-negotiable project principles.
   → [`.specify/memory/constitution.md`](.specify/memory/constitution.md)
2. **Spec** - WHAT the product does and WHY, with no technology. Numbered, testable
   requirements plus the full stat-derivation logic.
   → [`specs/001-core-character-sheet/spec.md`](specs/001-core-character-sheet/spec.md)
3. **Plan** - HOW: architecture, stack, data flow.
   → [`plan.md`](plan.md) · [`architecture.md`](architecture.md)
4. **Tasks** - ordered, testable work items; every task cites its FR/NFR/DR/ADR/SEC IDs.
   → [`tasks.md`](tasks.md)
5. **Implement** - code that satisfies tasks; every test traces to a requirement.

Nothing gets built without an approved requirement, and a task is "done" only when its
matching `QA-`/`SEC-T-` test verifies it. That traceability runs end to end: requirement
→ task → test.

## Engineering highlights

- **Clean Architecture, enforced.** `Domain` / `Application` / `Infrastructure` / `Api`
  layers with the dependency rule checked by a **NetArchTest** suite - the boundaries are
  tested, not just documented.
- **Pure, golden-fixture derivation.** All stat logic is pure functions with
  golden-fixture tests, which is what makes determinism verifiable.
- **Empirically calibrated.** The stat ceilings (`Cmax`) are calibrated from a real
  sample of GitHub accounts (`v2-firehose`, n=490), not guessed. See
  [`scripts/calibrate`](scripts/calibrate/README.md).
- **Abuse-tested.** A Docker load test runs the real API image against a mock GitHub
  (never the real one) to prove the rate-limit and budget-guard controls under bot-style
  attack. → [`loadtest/README.md`](loadtest/README.md)
- **Living threat model.** [`security.md`](security.md) carries a SEC-nnn control register
  reconciled to shipped code each pass, plus a digest-pinned + Trivy-scanned container
  supply chain.
- **14 ADRs.** Every boundary-shaping decision - and every deliberate *rejection* - is
  recorded with rationale in [`docs/adr/`](docs/adr/).

## Tech stack

.NET 10 · C# · Clean Architecture · GitHub GraphQL API · OpenAPI · xUnit + NetArchTest ·
Docker (chiseled, digest-pinned) · Google Cloud Run · Cloudflare.

**Deliberately not used:** MediatR, AutoMapper, Redis, API versioning, OAuth/user login,
GitHub App auth, CAPTCHA/WAF. Rationale for each is in [`docs/adr/`](docs/adr/).

## How derivation works (in brief)

- One authenticated GitHub **GraphQL** query per uncached lookup (rarely two: a
  hyper-active account that trips `RESOURCE_LIMITS_EXCEEDED` gets one budgeted
  reduced-query fallback - ADR-0013).
- A 12-month contribution window (GraphQL's hard limit).
- INT, for example, is stars summed over the top-100 starred repos (a documented cap).
- Rate limits are respected and results cached aggressively.

Full derivation logic lives in the spec; architecture diagrams are in
[`diagrams/`](diagrams/).

## Running locally

The .NET 10 SDK is required. The service needs a GitHub token (used only to authenticate
the service to the GitHub API - it is never exposed to clients):

```bash
dotnet test                                   # full suite, incl. architecture + golden tests
dotnet run --project src/Api                  # run the API
```

Set `GitHub:Token` via user-secrets or environment. See [`DEPLOYMENT.md`](DEPLOYMENT.md)
for the container build and Cloud Run runbook.

## Status

Implementation is **complete and green** in both repos - backend and frontend built,
tested, containerized for Cloud Run, load-tested, and security-hardened (`security.md`
Pass 5). Pre-launch hardening is in progress; not yet deployed. The go-live runbook is
[`DEPLOYMENT.md`](DEPLOYMENT.md).

## Companion repo

The **[frontend](../rolls-and-repos-frontend)** is the React 19 SPA that renders the
character sheet.

## License

_TODO: add a LICENSE file before making this repo public._
