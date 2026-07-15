# ADR-0008: Fine-grained, public-read PAT as the service token

**Status:** Accepted — 2026-07-15

## Context
The service needs one GitHub credential to authenticate to the GraphQL API
(ADR-0002). Token type sets the rate-limit ceiling and the blast radius if it
leaks.

## Decision
Use a **fine-grained Personal Access Token** scoped to **public read only**.
Store it via user-secrets (dev) and an env var / platform secret (prod); never
in `appsettings.json`, never in the client bundle.

## Consequences
- Satisfies "authenticates the service, not the subject" (NFR-002).
- Minimal blast radius if exposed; standard 5,000 pts/hr is ample with caching.
- If we ever need higher/scalable limits, revisit with a GitHub App (new ADR).

## Alternatives rejected
- Classic PAT: broader scopes than needed → larger blast radius.
- GitHub App: JWT + installation-token exchange + rotation is over-engineered
  for a single-tenant class project.
