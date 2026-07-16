# Implementation Plan — Rolls & Repos

**Status:** Draft · **Constitution:** v1.0.0 · **Spec:** `specs/001-core-character-sheet/spec.md` · **Requirements:** `requirements.md`

The HOW. Technology choices and architecture. Every section cites the
requirement IDs it satisfies so the plan stays traceable (Constitution I).

---

## 1. Technical Context

| Concern | Choice |
|---|---|
| Frontend | React 19 + TypeScript, built with Vite |
| Frontend server-state | TanStack Query (fetch, cache, retry, loading/error states) |
| Frontend styling | Tailwind CSS |
| Frontend testing | Vitest + React Testing Library |
| Backend | ASP.NET Core Web API on **.NET 10 (LTS)** |
| Backend architecture | Clean Architecture — 4 projects (Domain / Application / Infrastructure / Api) |
| GitHub access | GraphQL via `HttpClient` + `System.Text.Json` (no code-gen client) |
| Resilience | Polly (retry + exponential backoff, honors `Retry-After`) |
| Cache | `IMemoryCache` behind an `ICharacterCache` port, TTL 30 min |
| Backend testing | xUnit; golden-fixture unit tests on the Domain |
| Contract | REST JSON, `GET /api/character/{username}`; OpenAPI → generated TS types |

Decisions marked with alternatives are in §9.

---

## 2. Clean Architecture — the model (keep this in mind)

**The Dependency Rule:** source-code dependencies point **only inward**. An inner
layer never names an outer one.

```
        ┌─────────────────────────────────────────┐
        │  Api (Presentation) — ASP.NET, DI root   │   outer
        │   ┌───────────────────────────────────┐  │
        │   │ Infrastructure — GitHub client,    │  │
        │   │ cache, blocklist (adapters)        │  │
        │   │   ┌─────────────────────────────┐  │  │
        │   │   │ Application — use cases,     │  │  │
        │   │   │ ports (interfaces)          │  │  │
        │   │   │   ┌───────────────────────┐ │  │  │
        │   │   │   │ Domain — entities +   │ │  │  │
        │   │   │   │ derivation rules      │ │  │  │  inner
        │   │   │   │ (pure, no deps)       │ │  │  │
        │   │   │   └───────────────────────┘ │  │  │
        │   │   └─────────────────────────────┘  │  │
        │   └───────────────────────────────────┘  │
        └───────────────────────────────────────────┘
        dependencies point inward  →→→→→→→→→→→→→→→→
```

Seven principles this project leans on:
1. **Dependency Rule** — inner layers know nothing of outer ones.
2. **Dependency Inversion / Ports & Adapters** — the *Application* layer defines
   interfaces (ports); *Infrastructure* implements them (adapters). The GitHub
   client, cache, and blocklist are all swappable.
3. **Domain has zero framework references** — no ASP.NET, no `HttpClient`, no
   JSON attributes. Pure C#. This is what makes determinism (NFR-005) and
   pure-function testing (NFR-006) free.
4. **Boundaries crossed with plain DTOs** — GitHub's API shapes never leak
   inward; map to domain types at the Infrastructure edge (DR-004).
5. **Screaming Architecture** — names announce the domain (`CharacterSheet`,
   `AbilityScore`), not the framework.
6. **Composition root at the edge** — only the Api project wires concrete
   implementations to ports via DI. Everything else depends on abstractions.
7. **Testability by construction** — pure domain + inverted dependencies means
   the whole use case runs against in-memory fakes, no network.

---

## 3. Backend structure (Clean Architecture)

```
<repo root>/                    # this repo IS the backend; the frontend is a separate repo
  RollsAndRepos.slnx
  src/
    Domain/                     # inner core — depends on NOTHING
      Entities/
        CharacterSheet.cs        # aggregate: scores + class + level + subject
        AbilityScore.cs          # value object: name, value 3-20, explanation
        CharacterClass.cs        # enum + metadata (Fighter, Rogue, ...)
      Services/                  # pure derivation rules
        Normalizer.cs            # FR-013 log-normalization
        AbilityScoreCalculator.cs# FR-010..FR-014
        ClassAssigner.cs         # FR-020, FR-021 (tie-break)
        LevelCalculator.cs       # FR-022, FR-023
      ProfileSnapshot.cs         # immutable input value object (spec §10)

    Application/                 # use cases — depends on Domain only
      Abstractions/              # PORTS (interfaces)
        IGitHubProfileProvider.cs
        ICharacterCache.cs
        IBlocklist.cs
      GenerateCharacterSheet/
        GenerateCharacterSheetHandler.cs   # orchestrates the use case
        CharacterSheetDto.cs               # boundary DTO out

    Infrastructure/              # adapters — implements Application ports
      GitHub/
        GitHubGraphQlClient.cs   # IGitHubProfileProvider; DR-001..DR-003
        GitHubQuery.graphql      # the single query (spec research note)
        GitHubResponseModels.cs  # GitHub-shaped, never leaves this layer
      Caching/
        MemoryCharacterCache.cs  # ICharacterCache, TTL (NFR-008)
      Blocklist/
        ConfigBlocklist.cs       # IBlocklist (NFR-004)

    Api/                         # presentation + composition root
      Program.cs                 # DI wiring, endpoint, secrets, CORS
      Endpoints/CharacterEndpoint.cs  # GET /api/character/{username}
  tests/
    Domain.Tests/                # golden-fixture unit tests (NFR-006)
    Application.Tests/           # use case with fake ports
```

**Request lifecycle (data flow):**
```
GET /api/character/{user}
  → Api endpoint (thin: validate, call handler)
    → GenerateCharacterSheetHandler   (ADR-0012: blocklist authoritative on the resolved id)
        1. normalize login (trim + invariant lowercase)     (NFR-003, FR-004)
        2. ICharacterCache.TryGet(login)? (NFR-008) → on hit, IBlocklist.IsBlocked(cached id)?
                                                       → 404-style if blocked, else return
        3. IGitHubProfileProvider.Fetch → ProfileSnapshot (+ id, type)   (DR-001..004)
        4. IBlocklist.IsBlocked(id)?      (NFR-004, SEC-025) → 404-style if blocked
        5. non-User account?              (FR-005, ADR-0005) → personal-profiles-only
        6. Domain services derive CharacterSheet            (FR-010..023)
        7. ICharacterCache.Set(login)     (adapter owns TTL)
      → CharacterSheetDto
  → JSON response
```
Notes:
- Steps 3 is the only impure/IO step; it lives behind a port. Step 4 is pure and
  deterministic — seed any randomness from `ProfileSnapshot.AccountId` (NFR-005).
- Nonexistent user → provider returns "not found" → 404 + friendly message (FR-002).
- Rate-limit/error → return cached else 503 + retry message (FR-040); Polly handles
  backoff and `Retry-After` (NFR-008).

---

## 4. Frontend structure (React + TS)

The frontend is a **thin presenter** of the backend's `CharacterSheetDto`. No
derivation logic lives here — that stays in the Domain (single source of truth).

```
frontend/
  src/
    api/
      client.ts               # typed fetch wrapper
      types.ts                # generated from backend OpenAPI (the contract)
      useCharacter.ts         # TanStack Query hook (cache, retry, states)
    features/character/
      CharacterSheet.tsx       # renders 6 scores + class + level (FR-031)
      AbilityScoreCard.tsx     # shows score + its explanation (FR-030)
      ClassBadge.tsx
    features/lookup/
      UsernameForm.tsx         # input + submit (FR-001)
    components/                # shared presentational bits
    pages/
      HomePage.tsx
      SharePage.tsx            # shareable view (FR-032)
    App.tsx
  tests/                       # Vitest + RTL
```
- Loading / error / not-found UX (FR-002, FR-040) comes straight from TanStack
  Query states — no manual plumbing.
- Accessibility (NFR-007): semantic markup, contrast, keyboard nav, alt text on
  avatar/imagery.

---

## 5. The contract (FE ↔ BE boundary)

`GET /api/character/{username}` → `200` (the flat `CharacterSheetDto`; the authoritative
shape is the published `contract/openapi.v1.json`):
```jsonc
{
  "accountId":   583231,                         // GitHub's immutable numeric id
  "login":       "octocat",
  "avatarUrl":   "https://avatars.githubusercontent.com/u/583231",
  "abilities": [
    { "ability": "INT", "value": 17, "drivingMetric": "StarsTop100",
      "explanation": "12,400 stars across top repos", "tierIndex": 5 }
    // ... 6 total
  ],
  "class":              "Wizard",
  "level":              7,
  "overallRank":        5,                        // tierIndex of the highest ability
  "calibrationVersion": "v0-uncalibrated",
  "rankVersion":        "v0"
}
```
Note: the backend emits only `tierIndex` — never a color, effect, or tier name.
The frontend maps `tierIndex` → visual treatment via its rank-theme map (ADR-0011).
- `404` → user not found, opted-out, or not a personal profile (FR-002/005, NFR-004).
  Blocked is returned as the *same* generic 404 as not-found (SEC-025).
- `503` → upstream unavailable, no cache (FR-040).
- `400` → username fails GitHub's grammar (FR-004). Error bodies are RFC-7807
  ProblemDetails.
- Backend publishes OpenAPI (`contract/openapi.v1.json`); frontend generates `types.ts`
  from it → one contract, drift-gated in CI (Phase 6 CONTRACT, FE-2).

---

## 6. Cross-cutting concerns → requirements

| Concern | Approach | Reqs |
|---|---|---|
| Token secrecy | user-secrets (dev) / env var (prod); only in Infrastructure/Api | NFR-002 |
| Determinism | pure Domain; seed RNG from account id | NFR-005, FR-041 |
| Caching | `IMemoryCache`, 30-min TTL, key = login | NFR-008, FR-040 |
| Resilience | Polly retry + backoff, honor `Retry-After` | NFR-008, FR-040 |
| No persistence | cache only, no DB | NFR-003 |
| Opt-out | config-driven blocklist checked first | NFR-004 |
| Testing | golden fixtures for Domain; fake ports for Application | NFR-006 |

---

## 7. Constitution check
- [x] Spec contains no tech; all tech is here (I).
- [x] Domain is pure, framework-free → deterministic + testable (III, VI).
- [x] Public data only; token server-side only (II).
- [x] Fair floor (Level 1) handled in `LevelCalculator` (IV).
- [x] Explanations carried on every `AbilityScore` (V).

## 8. Testing strategy
- **Domain.Tests** — golden profiles: input `ProfileSnapshot` JSON → expected
  `CharacterSheet`. Covers FR-010..FR-023. Fast, no IO.
- **Application.Tests** — use case with fake provider/cache/blocklist. Covers the
  lifecycle branches (cached, blocked, not-found, error).
- **Frontend** — RTL component tests for states + accessibility roles.
- **Contract** — OpenAPI generation verified in CI.

## 9. Key decisions & alternatives (confirm or veto)
| Decision | Pick | Alternative | Why the pick |
|---|---|---|---|
| API style | Minimal APIs (thin endpoints) | MVC Controllers | Reinforces "presentation is thin"; less ceremony |
| GraphQL client | `HttpClient` + JSON | StrawberryShake (typed) | Less magic, easier to learn/debug for a class |
| Cache | `IMemoryCache` | Redis / distributed | Sufficient at class scale; port lets us swap later |
| Styling | Tailwind | CSS Modules | Fast iteration, common in industry |
| Repo layout | one repo, `/frontend` + `/backend` | two repos | Simpler for coursework |
| Use-case invocation | direct DI of handler | **MediatR (rejected)** | One handler — MediatR is pure indirection (ADR-0010) |
| Error signaling | result type → HTTP in Api | typed exceptions | Control-flow outcomes aren't exceptions (ADR-0004) |
| Mapping | hand-written `ToDto`/`ToSnapshot` | AutoMapper (rejected) | Explicit, debuggable; hides nothing |
| Dependency-rule enforcement | `NetArchTest` suite | review only | Makes the rule executable (ADR-0009) |
| Endpoint abuse protection | per-IP limit + global budget guard | per-IP only | Caps the scarce resource vs IP rotation (ADR-0007) |

> **Explicitly rejected to prevent scope creep:** MediatR, AutoMapper,
> `OneOf`/`LanguageExt`, Redis, StrawberryShake, API versioning, OAuth login,
> GitHub App auth, CAPTCHA/WAF. See `docs/adr/` for rationale.

### Error-handling contract (the boundary shape)
```
GenerateCharacterSheetHandler → GenerateResult:
    Success(CharacterSheetDto) | NotFound | Blocked | Unavailable | NotAPerson
Api endpoint maps:  Success→200 · NotFound/Blocked/NotAPerson→404 · Unavailable→503
```
Genuinely exceptional faults (bugs/misconfig) throw and surface as 500. The
endpoint is the only layer that knows HTTP status codes exist.

## 10. Next phase → `tasks.md`
Derive ordered, testable tasks from this plan: scaffold solution → Domain +
tests → Application + tests → Infrastructure (GitHub client, cache) → Api
endpoint + OpenAPI → frontend. Each task cites its requirement IDs.
