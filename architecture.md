# Architecture - Rolls & Repos

**Status:** Draft · **Constitution:** v1.0.0

The canonical architecture reference. `plan.md` says *what* we build for the
Core feature; this says *how the system is structured* and stays true across
features. When a "which layer does this belong in?" question comes up, this doc
answers it (see §9).

---

## 1. Style: Clean Architecture (Ports & Adapters)

**The one rule - the Dependency Rule:** source-code dependencies point **only
inward**. Inner layers must not know outer layers exist.

```
   Frameworks & Drivers   →  Api (ASP.NET), React, HttpClient, IMemoryCache
   Interface Adapters     →  GitHub client, cache adapter, endpoints, DTOs
   Application (Use Cases)→  GenerateCharacterSheet handler + ports
   Entities (Domain)      →  CharacterSheet, AbilityScore, derivation rules

   dependency direction:   outer ───────────────▶ inner   (never the reverse)
```

Consequences we rely on:
- The Domain compiles with **zero** third-party references → deterministic and
  unit-testable with no mocks (Constitution III, VI).
- External systems (GitHub, cache) are **details** behind interfaces → swappable
  and fakeable.
- The web framework is a delivery mechanism, not the center of the app.

---

## 2. Layers & responsibilities

### Domain (innermost)
- **Contains:** entities/value objects (`CharacterSheet`, `AbilityScore`,
  `CharacterClass`, `ProfileSnapshot`) and pure derivation services
  (`Normalizer`, `AbilityScoreCalculator`, `ClassAssigner`, `LevelCalculator`).
- **May depend on:** nothing (only the base language/runtime).
- **Must NOT contain:** `HttpClient`, ASP.NET types, JSON attributes, DI,
  logging, `DateTime.Now`, `Random` without a seed, any IO.
- **Rule:** everything here is a pure function of its inputs.

### Application (use cases)
- **Contains:** the use-case handler (`GenerateCharacterSheetHandler`), boundary
  DTOs it returns, and **ports** (interfaces) it needs:
  `IGitHubProfileProvider`, `ICharacterCache`, `IBlocklist`.
- **May depend on:** Domain only.
- **Owns the orchestration**, not the mechanism: it decides the *order*
  (cache → fetch → blocklist → not-a-person → derive → cache), but delegates each
  mechanism to a port. The id-keyed blocklist is checked on the *resolved* numeric
  id and stays authoritative even over a warm cache hit (ADR-0012).
- **Rule:** depends on abstractions, never on concrete infrastructure.

### Infrastructure (adapters)
- **Contains:** concrete implementations of the ports -
  `GitHubGraphQlClient`, `MemoryCharacterCache`, `ConfigBlocklist` - plus
  GitHub-shaped response models and the GraphQL query text.
- **May depend on:** Application (to implement its interfaces) and Domain.
- **Rule:** GitHub's data shapes never leave this layer; map to `ProfileSnapshot`
  at the boundary.

### Api (presentation + composition root)
- **Contains:** `Program.cs` (DI wiring, config, CORS, OpenAPI), the minimal-API
  endpoint, and domain→DTO response mapping.
- **May depend on:** all layers - but **only** to wire concrete types to ports.
- **Rule:** endpoints are thin - validate input, call the handler, map the
  result. No business logic.

---

## 3. Ports & adapters catalog

| Port (Application) | Adapter (Infrastructure) | Responsibility |
|---|---|---|
| `IGitHubProfileProvider` | `GitHubGraphQlClient` | resolve a login → `ProfileSnapshot` via GitHub GraphQL; on a `RESOURCE_LIMITS_EXCEEDED` rejection, transparently degrade to one reduced query and flag contribution detail unmeasurable (ADR-0013, DR-005) |
| `ICharacterCache` | `MemoryCharacterCache` | get/set by login with TTL |
| `IBlocklist` | `ConfigBlocklist` | is this numeric id opted out? (ADR-0012) |

To test the use case, substitute in-memory fakes for all three - no network, no
timers, fully deterministic.

---

## 4. Data across boundaries (mapping chain)

Each boundary has its own model; nothing leaks through. Map at every edge.

```
GitHub JSON
  → GitHubResponseModels     (Infrastructure; GitHub's shape)
  → ProfileSnapshot          (Domain input; our shape, immutable)
  → CharacterSheet           (Domain output; entities)
  → CharacterSheetDto        (Application boundary DTO)
  → JSON response            (Api)
```

Why: a change to GitHub's API touches only the first mapping. A change to the
wire contract touches only the last. The Domain is insulated from both.

---

## 5. Determinism & purity (Constitution III)

- All derivation is a pure function: `ProfileSnapshot → CharacterSheet`.
- **Time-free Domain (ADR-0006):** Infrastructure pre-computes every time-derived
  quantity (age, windowed totals) into the snapshot; the Domain receives only
  integers and never references a clock.
- **No randomness in Core:** derivation is pure arithmetic; identity is anchored
  on the immutable `AccountId` (ADR-0003), not the mutable login. Any future
  flavor variety must be a pure function of the id, not `Random`.
- The only nondeterministic/IO step is `IGitHubProfileProvider.Fetch`, quarantined
  in Infrastructure behind a port.
- Result: identical snapshot ⇒ identical sheet, and the whole use case is
  reproducible in tests.

### Error-handling across boundaries (ADR-0004)
The handler returns a **result type**, not exceptions, for control-flow outcomes:
```
GenerateResult = Success(dto) | NotFound | Blocked | Unavailable | NotAPerson
```
Only the Api endpoint maps these to HTTP (200 / 404 / 503). Exceptional faults
throw → 500. This keeps HTTP knowledge in the one layer that owns HTTP.

### No end-user authentication (ADR-0002)
No visitor/subject accounts, sessions, or login exist. The only credential is a
server-side fine-grained PAT (ADR-0008) authenticating the service to GitHub;
it never reaches a client. Endpoint abuse is handled by rate limiting (ADR-0007),
not identity.

---

## 6. Frontend architecture (thin presenter)

The browser renders the backend's `CharacterSheetDto`; it holds **no derivation
logic** (single source of truth stays in Domain). Layered too:

```
api/         data access - typed client, generated contract types, query hooks
features/    feature-scoped UI (character, lookup)
components/  shared presentational, logic-free
pages/       route composition
```
- Server-state (fetch, cache, retry, loading/error/not-found) → TanStack Query.
- Contract types are generated from the backend's OpenAPI → no drift.
- **Rank presentation (ADR-0011):** a single rank-theme map (`tierIndex` →
  name/color/gradient/effect), ideally exposed as CSS custom properties, is the
  sole source of rank UX. The backend emits only `tierIndex`; changing the entire
  look (names, colors, effects, tier count visuals) is a one-file frontend edit.

---

## 7. Cross-cutting

- **Composition root:** only `Api/Program.cs` binds concrete adapters to ports.
- **Secrets:** GitHub token via user-secrets (dev) / env var (prod); reachable
  only in Infrastructure/Api, never the client (Constitution II).
- **Caching:** `IMemoryCache`, 30-min TTL, keyed by login.
- **Resilience:** Polly retry + exponential backoff, honoring `Retry-After`.
- **Errors:** not-found/blocked → 404; upstream down + no cache → 503; never a
  crash (FR-002, FR-040, NFR-004).

---

## 8. Reference solution layout
```
# This repo IS the backend; the frontend is a separate repo (rolls-and-repos-frontend).
RollsAndRepos.slnx           # solution at repo root
src/
  Domain/
  Application/
  Infrastructure/
  Api/
tests/
  Domain.Tests/          # rules + monotonicity property test
  Application.Tests/     # lifecycle branches (cached/blocked/not-found/error)
  Api.Tests/             # result → HTTP status mapping
  Architecture.Tests/    # NetArchTest - dependency rule (ADR-0009)
```

---

## 9. "Which layer does this go in?" - decision guide

| If the code… | It goes in… |
|---|---|
| is a rule about scores/class/level, with no IO | **Domain** |
| decides the order of steps for a use case | **Application** (handler) |
| defines *what* an external dependency must do | **Application** (port) |
| talks to GitHub, a cache, a file, the clock, the network | **Infrastructure** |
| parses/knows GitHub's specific JSON shape | **Infrastructure** |
| binds interfaces to implementations (DI) | **Api** (composition root) |
| reads the HTTP request or writes the HTTP response | **Api** (endpoint) |
| renders pixels | **Frontend** |

If unsure, ask: *"does this depend on a framework or the outside world?"* If yes,
it belongs in an outer layer, behind a port.
