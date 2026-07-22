# Tasks - Rolls & Repos

**Status:** Draft · **Constitution:** v1.0.0 · Derived from `requirements.md`, `plan.md`, `architecture.md`, `security.md`, `docs/adr/`.

The ordered build plan. Every task cites the IDs it satisfies (`FR`/`NFR`/`DR` →
`requirements.md`, `ADR-nnnn` → `docs/adr/`, `SEC-nnn` → `security.md §7a`), its
dependencies, and a testable "done when". Built inner→outer per the Dependency
Rule (ADR-0001).

## How to use
- **ID scheme:** `DOM-` Domain · `BE-` backend App/Infra/Api · `FE-` frontend · `QA-` tests · `SEC-T-` security verification. IDs are stable; cite them in commits, PRs, and test traits (e.g. `[Trait("task","DOM-8")]`).
- **Status legend:** ⬜ todo · �doing · ✅ done.
- **Naming:** the immutable, pre-time-resolved numeric Domain input is **`ProfileSnapshot`** (spec §10); some drafts called it `ProfileMetrics` - `ProfileSnapshot` is canonical.
- Security is woven in: build tasks cite the `SEC-nnn` they implement; `SEC-T-` tasks are the explicit *verification* on top.

## Critical path (phases)
```
0 Foundations ✅ → 1 Scaffold ✅ → 2 Domain ✅ → 3 Application ✅ → 4 Infrastructure ✅
→ 5 Api/host ✅ → 6 Contract handoff ✅ → 7 Frontend ✅ → 8 CI integration ✅
(deferred: Calibration, Deploy · recurring: Threat-model pass)
```

## Test ownership
| Layer | Owns |
|---|---|
| Domain.Tests | derivation rules, monotonicity property, golden fixtures, determinism |
| Application.Tests | use-case lifecycle branches via fake ports |
| Api.Tests | result→HTTP status mapping, no-leak 500 |
| Architecture.Tests | dependency rule (NetArchTest) |
| Frontend (Vitest/RTL) | render, query states, rank-theme lookup, XSS inertness |

---

## Phase 0 - Foundations ✅ (done this session)
- ✅ Two private repos (`rolls-and-repos-backend` = system of record, `rolls-and-repos-frontend`), `.gitignore`, ADRs 0001–0011.
- ✅ CI security pipeline both repos: gitleaks, semgrep (SHA-pinned actions), Dependabot (alerts+auto-fix+cooldowned weekly), SCA gate. Satisfies **SEC-013, SEC-022** (partial - activate on code).

## Phase 1 - Backend solution scaffold
- ✅ **BE-1** Scaffold `RollsAndRepos.slnx` + 4 projects (Domain/Application/Infrastructure/Api) targeting net10.0, `Nullable`+`TreatWarningsAsErrors`, inward-only project refs. - *Satisfies:* ADR-0001, NFR-013. *Depends:* none. *Done:* `dotnet build` green on empty host; no outward refs.
- ✅ **QA-9** `Architecture.Tests` (NetArchTest): Domain refs nothing outward; App→Domain only; Infra/Api don't leak inward. *(subsumes DOM-16)* - *Satisfies:* NFR-013, ADR-0009. *Depends:* BE-1. *Done:* a deliberate bad `using` fails the suite (verified once).

## Phase 2 - Domain (pure core)
- ✅ **DOM-1** Domain project skeleton, pure/framework-free. - *Satisfies:* NFR-005/006, ADR-0006. *Done:* no third-party/HttpClient/ASP.NET/JSON/DI/`DateTime`/`Random`/IO (static-usings check).
- ✅ **DOM-2** `ProfileSnapshot` immutable input (AccountId + integer-only, time-resolved metrics; nullable allowed). - *Satisfies:* FR-012, FR-006, FR-041, ADR-0003/0006. *Depends:* DOM-1.
- ✅ **DOM-3** Versioned calibration table (`Cmax` + `calibrationVersion`, flagged uncalibrated). - *Satisfies:* FR-014, FR-015. *Depends:* DOM-1. *Done:* changing a `Cmax` forces a version bump (table-consistency test).
- ✅ **DOM-4** Versioned rank-threshold table (`rankVersion`, ascending, count = length, no names/colors). - *Satisfies:* FR-050/054/055/056, ADR-0011. *Depends:* DOM-1.
- ✅ **DOM-5** `Normalizer` (log formula, single `AwayFromZero` round, null→0). - *Satisfies:* FR-013/013a/013c, NFR-005. *Depends:* DOM-3. *Done:* `v=0→3`, `v=Cmax→20`.
- ✅ **DOM-6** `AbilityScore` value object (3–20, driving metric, explanation, tierIndex). - *Satisfies:* FR-010/011/030. *Depends:* DOM-2.
- ✅ **DOM-7** Ability→Class map (STR→Fighter … CHA→Bard, total). - *Satisfies:* FR-020. *Depends:* DOM-1.
- ✅ **DOM-8** `AbilityScoreCalculator` (six scores; CON blends continuous `f(v)` then rounds once). - *Satisfies:* FR-010/012/013b/013c, NFR-005. *Depends:* DOM-5,6,2.
- ✅ **DOM-9** Invariant-culture explanation text (per-ability template). - *Satisfies:* FR-016/030. *Depends:* DOM-8. *Done:* byte-identical under non-English culture.
- ✅ **DOM-10** `ClassAssigner` + tie-break `INT>WIS>DEX>CHA>CON>STR`. - *Satisfies:* FR-020/021. *Depends:* DOM-7,8.
- ✅ **DOM-11** `LevelCalculator` (70/30 blend, floor 1). - *Satisfies:* FR-022/013b/023, NFR-005. *Depends:* DOM-5.
- ✅ **DOM-12** `RankCalculator` (tierIndex bucketing; overall = highest ability's tier; emits only tierIndex+rankVersion). - *Satisfies:* FR-050/051/052/055, ADR-0011. *Depends:* DOM-4,8,10.
- ✅ **DOM-13** `CharacterSheet` aggregate (scores+class+level+overall rank+versions). - *Satisfies:* FR-031/015/055/041. *Depends:* DOM-8..12.
- ✅ **QA-1** Golden-fixture harness + schema (anonymized numeric-only, version-tagged, PII-guard test). - *Satisfies:* NFR-006, FR-015/055. *Depends:* DOM-13.
- ✅ **QA-2** Golden fixtures: scores/class/level/tie-break/rounding/blend. - *Satisfies:* FR-010–013b, FR-020–022. *Depends:* QA-1, DOM-5,8,10,11.
- ✅ **QA-3** Fair-floor & empty-value fixtures (null→0→floor; zero-activity→Level 1; dignified lowest tier; org boundary). - *Satisfies:* FR-013c/003/023/054. *Depends:* QA-2.
- ✅ **QA-4** Monotonicity property test (score & tier non-decreasing in metric). - *Satisfies:* FR-013d/053, NFR-006. *Depends:* QA-2.
- ✅ **QA-5** Determinism test (same snapshot → byte-identical sheet; no clock/RNG). - *Satisfies:* FR-041, NFR-005. *Depends:* QA-2.
- ✅ **QA-6** Tier bucketing & version-stamp fixtures (count=table length; only tierIndex+rankVersion). - *Satisfies:* FR-050/051/052/055/056. *Depends:* QA-2.

## Phase 3 - Application (use cases)
- ✅ **BE-2** Ports: `IGitHubProfileProvider`, `ICharacterCache`, `IBlocklist` (framework-free). - *Satisfies:* DR-001, NFR-003/004/008. *Depends:* BE-1, DOM-2.
- ✅ **BE-3** `GenerateResult` union (`Success|NotFound|Blocked|Unavailable|NotAPerson`) + `CharacterSheetDto` + hand-written `ToDto`. - *Satisfies:* FR-002/005/040, ADR-0004. *Depends:* BE-1, DOM-13.
- ✅ **BE-4** `GenerateCharacterSheetHandler` orchestration: cache→fetch→blocklist(id)→not-a-person→derive→cache (normalize login once; blocklist authoritative on the resolved id, ADR-0012; framework-free). - *Satisfies:* FR-006/040/041, NFR-003/004/005, **SEC-025**, ADR-0012. *Depends:* BE-2,3, DOM services.
- ✅ **QA-7** Application lifecycle tests with fake ports (blocked / cache-hit / not-found / not-a-person / unavailable / success-writes-cache; + warm-hit blocklist authority). - *Satisfies:* FR-002/005/040, NFR-004, ADR-0004/0012. *Depends:* BE-4, QA-2.

## Phase 4 - Infrastructure (adapters)
- ✅ **BE-5** GitHub GraphQL response models (`internal`, never leak). - *Satisfies:* DR-001/002/004. *Depends:* BE-1.
- ✅ **BE-6** Map response → `ProfileSnapshot`: pre-compute age/window/streak, top-100 star sum, distinct languages, org/bot→not-a-person; STJ `MaxDepth` + max-byte limit. - *Satisfies:* DR-002/003/004, NFR-003/005, ADR-0006, FR-005, **SEC-006**. *Depends:* BE-5, DOM-2.
- ✅ **BE-7** `GitHubGraphQlClient : IGitHubProfileProvider` - one POST, login **only** as `$login` variable, token+User-Agent headers, outcomes (NotFound/NotAPerson/Unavailable) never throw, token never logged. - *Satisfies:* FR-001/002/005/006, DR-001/002/003, NFR-002, **SEC-001**. *Depends:* BE-2,5,6.
- ✅ **BE-8** `MemoryCharacterCache : ICharacterCache` - `IMemoryCache` with `SizeLimit`+`Size`, 30-min absolute TTL, keyed by normalized login. - *Satisfies:* NFR-003/008, FR-040, ADR-0003, **SEC-005**. *Depends:* BE-2.
- ✅ **BE-9** `ConfigBlocklist : IBlocklist` - config set of numeric ids, id-match only, empty config = nothing blocked. - *Satisfies:* NFR-004, FR-006, ADR-0003, **SEC-025**. *Depends:* BE-2.
- ✅ **SEC-T-2** GraphQL variable-parameterization test (injection-style login appears only as JSON-escaped variable; `.graphql` doc byte-identical). - *Controls:* SEC-001. *Depends:* BE-7.
- ✅ **SEC-T-6** STJ `MaxDepth` + `MaxResponseContentBufferSize` fail-safe on over-deep/oversized payload; `errors[]` handled. - *Controls:* SEC-006, SEC-011. *Depends:* BE-6,7.
- ✅ **SEC-T-13** SSRF guard: assert GraphQL endpoint is a non-user-derived constant and no outbound call targets a host other than `api.github.com` (avatars never fetched). - *Controls:* SEC-014, SEC-001. *Depends:* BE-7.

## Phase 5 - Api / host ✅
- ✅ **BE-10** Minimal endpoint `GET /api/character/{username}` (direct handler DI, no MediatR) + regex validation → 400 pre-upstream. - *Satisfies:* FR-001/004, NFR-009, ADR-0010, **SEC-012**. *Depends:* BE-4. *Done:* `CharacterEndpoint` maps the route; source-generated grammar regex + length-cap reject bad input with 400 before any fetch (`UsernameValidationTests`).
- ✅ **BE-11** `GenerateResult`→HTTP: 200 / 404 / 503 with RFC-7807 ProblemDetails; 500 via exception handler, no leak; only layer knowing HTTP. - *Satisfies:* FR-002/005/040, NFR-004, ADR-0004, **SEC-007**. *Depends:* BE-10, BE-3. *Done:* exhaustive `switch` over the union → `Results.Ok`/`Results.Problem`; `AddProblemDetails` + `UseExceptionHandler` (non-dev). Blocked returns the *same* generic 404 as NotFound (opt-out indistinguishability, SEC-025).
- ✅ **BE-12** DI composition root + fail-fast PAT (user-secrets/env, never appsettings; throw if missing). - *Satisfies:* NFR-002/013, ADR-0008/0010, **SEC-002**. *Depends:* BE-4,7,8,9. *Done:* `AddCharacterSheetInfrastructure` binds options + `ValidateOnStart` on a non-empty token; `UserSecretsId` set on Api; startup throws when the token is missing (`FailFastConfigurationTests`).
- ✅ **BE-13** Typed `HttpClient` via factory + Polly: timeout, retry 5xx/429 only, honor `Retry-After`, never 404, capped. - *Satisfies:* NFR-008, FR-040, **SEC-011**. *Depends:* BE-7,12. *Done:* `AddHttpClient<IGitHubProfileProvider,GitHubGraphQlClient>` + `AddResilienceHandler` (Polly v8: exponential+jitter retry on 5xx/429/transport only, `ShouldRetryAfterHeader`), 15s overall timeout + 2 MiB buffer cap.
- ✅ **BE-14** Two-layer rate limiting: per-IP `RateLimiter` + concurrency cap + atomic global GitHub-budget bucket → cache-or-503. - *Satisfies:* NFR-010/008, ADR-0007, **SEC-003**. *Depends:* BE-10,12. *Done:* per-IP fixed-window + global concurrency limiter (Api); `GitHubBudget` atomic windowed guard + `BudgetedGitHubProfileProvider` decorator → Unavailable→503 without spending quota (Infra).
- ✅ **BE-15** HTTPS redirection + HSTS (non-dev) + CORS config allowlist, no credentials. - *Satisfies:* NFR-011, **SEC-008, SEC-009**. *Depends:* BE-12. *Done:* `UseHsts`+`UseHttpsRedirection` (non-dev, HttpsPort 443); config-driven CORS allowlist, never `AllowCredentials` (`TransportAndCorsTests`).
- ✅ **BE-16** Structured logging, operational fields only, no PII/token/bodies. - *Satisfies:* NFR-012/001/002, **SEC-010**. *Depends:* BE-12. *Done:* one structured log per request (outcome/status/elapsed) keyed on a login *hash*, never the login/token/body (`LoggingTests`).
- ✅ **BE-17** `/health` + OpenAPI doc (200 DTO + 400/404/503 ProblemDetails schema). - *Satisfies:* NFR-012, FR-002, plan §5. *Depends:* BE-12. *Done:* `/health`→200; `AddOpenApi`/`MapOpenApi` with `.Produces`/`.ProducesProblem` metadata, mapped only outside Production (`OpenApiAndHealthTests`).
- ✅ **QA-8** Api status-mapping tests (404 not-found/blocked/not-a-person; 503 unavailable; 500 no-leak; 400 invalid; HTTP only in Api). - *Satisfies:* FR-002/005/040, NFR-004/012, ADR-0004. *Depends:* BE-11. *Done:* `StatusMappingTests` (200/404/503/500-no-leak) + `UsernameValidationTests` (400); "HTTP only in Api" already enforced by the dependency-rule tests.
- ✅ **SEC-T-1** Secret fail-fast + no-secret/PII-in-logs test across all paths. - *Controls:* SEC-002, SEC-010. *Depends:* BE-12,16. *Done:* fail-fast in `FailFastConfigurationTests`; `LoggingTests` asserts the login/token/`Bearer` never appear in logs across found/not-found/unavailable/invalid paths.
- ✅ **SEC-T-3** Username regex + ReDoS-safe compile (`Compiled`+`matchTimeout`, length-cap first; 40+ char returns 400 fast, no GitHub call). - *Controls:* SEC-012, SEC-020. *Depends:* BE-10. *Done:* `UsernameValidationTests` proves invalid/over-length input 400s with `FetchCount == 0`; regex is `[GeneratedRegex]` (compile-time) with `matchTimeoutMilliseconds: 100`; mutation-verified load-bearing. *(SEC-020 is a frontend control - tracked in the FE repo.)*
- ✅ **SEC-T-4** Rate-limiter + budget-guard concurrency test (atomic, no oversell; IP-rotation can't beat global ceiling). - *Controls:* SEC-003. *Depends:* BE-14. *Done:* `GitHubBudgetTests` fires 1,000 concurrent acquires against a limit of 100 → exactly 100 granted (no oversell); the ceiling is global (no IP dimension). Per-IP 429 in `RateLimitTests`.
- ✅ **SEC-T-5** `ForwardedHeaders` allowlist; spoofed `X-Forwarded-For` doesn't fool limiter/logging. - *Controls:* SEC-004. *Depends:* BE-14,16. *Done:* `RateLimitTests` rotates a spoofed `X-Forwarded-For` and is still limited (header ignored with no trusted proxy). **Fixed a footgun:** clearing both proxy lists makes the middleware trust *all* XFF - now XFF is honoured only when a proxy allowlist is configured.
- ✅ **SEC-T-7** Prod no-leak 500 test + OpenAPI/Swagger returns 404 in Production. - *Controls:* SEC-007, SEC-026. *Depends:* BE-11,17. *Done:* prod 500 no-leak in `StatusMappingTests`; `OpenApiAndHealthTests` proves `/openapi/v1.json` is 200 outside Production and 404 in Production.
- ✅ **SEC-T-8** Transport/CORS/cache-cap hardening test (HSTS present; only allowlisted origins; no `Allow-Credentials`; eviction+TTL verified). - *Controls:* SEC-005, SEC-008, SEC-009. *Depends:* BE-8,15. *Done:* `TransportAndCorsTests` (HSTS header, http→https redirect, allowlisted-only CORS, no credentials); TTL expiry in `MemoryCharacterCacheTtlTests`; entry-cap Size in `MemoryCharacterCacheTests`.
- ✅ **SEC-T-9** Blocklist-authority ordering test with `ConfigBlocklist` (blocked id refused on the resolved identity before any sheet is served/derived, warm or cold; rename can't evade, ADR-0012). - *Controls:* SEC-025. *Depends:* BE-4,9, QA-7. *Done:* `BlocklistOrderingTests` drives the real `ConfigBlocklist` end-to-end - cold + warm-cache refusal (no sheet served, provider un-called on warm hit) + indistinguishable-from-NotFound; mutation-verified the warm-path guard bites.

## Phase 6 - Contract handoff ✅ *(backend publish + drift; `types.ts` consumption is FE-2)*
- ✅ **CONTRACT** Publish OpenAPI from BE-17; frontend generates `types.ts` from it. - *Satisfies:* plan §5. *Depends:* BE-17. *Done:* published `contract/openapi.v1.json` (the flat `CharacterSheetDto` + ProblemDetails; request-derived `servers` stripped); `OpenApiContractTests` is the drift gate (verify by default, `UPDATE_CONTRACT=1` to refresh via `scripts/update-contract.sh`); CI drift check green (`.github/workflows/contract.yml` regenerates + `git diff --exit-code`); `plan.md §5` reconciled to the real DTO; `contract/README.md` documents the handoff. **`types.ts` generation is FE-2** (Phase 7, `rolls-and-repos-frontend`) - blocked on the FE scaffold (FE-1).

## Phase 7 - Frontend (thin presenter) ✅ *(all in `rolls-and-repos-frontend`, branch `phase-7-frontend`)*
- ✅ **FE-1** Scaffold Vite+React19+TS+Tailwind+Vitest/RTL; ESLint `react/no-danger` + `jsx-a11y` fail the build. - *Satisfies:* plan §4, **SEC-015**, NFR-007. *Depends:* none. *Done:* Vite 8 + React 19.2 + strict TS + Tailwind 4 + Vitest 4/RTL; ESLint 9 flat config makes `react/no-danger` + jsx-a11y **errors** (probe-verified); committed lockfile (`npm ci`). Pins: TS ~5.9 (typescript-eslint peers `<6.1`; `latest` = 7.x native port), ESLint 9 (plugin-react lacks 10).
- ✅ **FE-2** OpenAPI→`types.ts` (openapi-typescript) + CI drift gate. - *Satisfies:* plan §5. *Depends:* FE-1, CONTRACT. *Done:* vendored `contract/openapi.v1.json` (+ `sync-contract.sh`); `gen:types` deterministic (byte-identical); `ci.yml` regenerates + `git diff --exit-code`.
- ✅ **FE-3** `safeUrl()` util (https-only, avatar host allowlist, placeholder). - *Satisfies:* **SEC-016**. *Depends:* FE-1. *Done:* `safeAvatarUrl`/`safeHttpsUrl` (built-in URL, https-only, `.githubusercontent.com` subdomain pin); null-on-fail, never throws; branch-killing tests (scheme/lookalike/apex).
- ✅ **FE-4** Typed fetch client, `encodeURIComponent` path. - *Satisfies:* FR-001, **SEC-020**. *Depends:* FE-2,3. *Done:* `requestCharacter` percent-encodes the segment; status→typed `ApiError` (400 invalid/404 not_found/503 unavailable/other server/reject network/bad-json malformed); returns raw body for the guard.
- ✅ **FE-5** Runtime response-shape guard → friendly error, never crash. - *Satisfies:* FR-040, **SEC-021**. *Depends:* FE-4. *Done:* `parseCharacterSheet` validates + coerces the number|string ints (STJ wire form) into a normalized `CharacterSheet`; throws `malformed` ApiError on any deviation.
- ✅ **FE-6** `useCharacter` TanStack Query hook (loading/success/not-found(404)/error(503); Level-1 success). - *Satisfies:* FR-002/003/040. *Depends:* FE-4,5. *Done:* wraps client+guard; Level-1 = ordinary success; exported `shouldRetry` fails fast on terminal outcomes, retries transient twice.
- ✅ **FE-7** `UsernameForm` (client-side regex, accessible error, blocked-on-invalid). - *Satisfies:* FR-001/004, **SEC-020**. *Depends:* FE-4. *Done:* client-side `^[a-zA-Z0-9-]{1,39}$` (backend-mirrored, linear/no-ReDoS); blocks the request on invalid; label + aria-invalid/aria-describedby + `role=alert`.
- ✅ **FE-8** Rank-theme map via CSS classes/custom properties (no inline `style`; count=map length; dignified lowest). - *Satisfies:* FR-057/054, ADR-0011, **SEC-018**. *Depends:* FE-1. *Done:* 6-tier `RANK_TIERS` (Common…Mythic) count-locked to `RankThresholdTable.Default` (v0); colour via `.rank-tier-*` classes + `--rank-accent`, never inline; `rankTier()` clamps out-of-range; dignified lowest.
- ✅ **FE-9** `AbilityScoreCard` + `ClassBadge` (escaped text only). - *Satisfies:* FR-030/020, **SEC-015**. *Depends:* FE-2,8. *Done:* escaped JSX text; card shows value + driving metric + explanation + tier accent; XSS-inert tests.
- ✅ **FE-10** `CharacterSheet` composition (6 scores, class, level, tiers, overall rank; zero derivation). - *Satisfies:* FR-031/050/051/057, ADR-0011. *Depends:* FE-6,9. *Done:* composes avatar+login+class+level+overall-rank tier + 6 cards; only logic is the presentation-layer rankTier lookup; asserted no inline styles.
- ✅ **FE-11** Avatar `<img>` hardening (`safeUrl` + `referrerpolicy=no-referrer` + `loading=lazy` + alt). - *Satisfies:* FR-031, **SEC-016, SEC-024**. *Depends:* FE-3,10. *Done:* `Avatar` component - safeAvatarUrl gate + initial placeholder; `referrerpolicy="no-referrer"`, `loading="lazy"`, descriptive alt.
- ✅ **FE-12** `HomePage` + `SharePage` (shareable read-only, no auth). - *Satisfies:* FR-001/032, NFR-009. *Depends:* FE-6,7,10. *Done:* HomePage form+result+copyable share link (writes `?u=`); read-only SharePage on `?view=share`; tiny URL-state via `useSyncExternalStore` (**no router dependency**, §7); anonymous.
- ✅ **FE-13** Strict production CSP incl. `frame-ancestors 'none'`; zero CSP console violations. - *Satisfies:* NFR-011, **SEC-017, SEC-023**. *Depends:* FE-8,11. *Done:* one CSP source → build-time `<meta>` + generated `dist/_headers` (frame-ancestors is header-only) + nosniff/Referrer-Policy/X-Frame-Options/COOP; inline style banned (`react/forbid-dom-props`); verified **zero** inline script/style in the built bundle.
- ✅ **FE-14** Accessibility pass (WCAG 2.1 AA incl. tier-token contrast). - *Satisfies:* NFR-007, FR-054. *Depends:* FE-10,12. *Done:* fixed AA contrast (footer/input borders), light color-scheme; axe-core pass on both views (0 violations); numeric tier-token contrast ≥4.5:1 (jsdom can't render colour, so axe color-contrast is verified separately).
- ✅ **FE-15** Vitest+RTL suite incl. inert-`<script>`-name XSS test *(covers QA-10/11/12)*. - *Satisfies:* FR-002/003/040, NFR-007, **SEC-015, SEC-021**. *Depends:* FE-5,6,9,10,11,14. *Done:* 21-file / 82-test suite; full-sheet inert-`<script>`/iframe/svg XSS test; every query state incl. malformed-200→friendly error.
- ✅ **FE-16** Frontend dep+bundle CI gate (`npm ci`+`npm audit`; grep bundle for token patterns; no prod source maps). - *Satisfies:* **SEC-019, SEC-022**. *Depends:* FE-1. *Done:* `check-bundle.sh` (no `.map`, no `ghp_`/`github_pat_` patterns; planted-token-verified) wired in `ci.yml`; `npm audit` High/Critical gate in `security.yml` (SEC-022); `build.sourcemap:false`.

## Phase 8 - CI integration ✅
- ✅ **QA-13** CI runs all suites on push (Domain/Application/Api/Architecture + frontend Vitest) as required checks; OpenAPI+types drift gate; any failure fails build. - *Satisfies:* NFR-006/013. *Depends:* all test tasks. *Done (backend):* `.github/workflows/ci.yml` builds warnings-as-errors + runs every .NET suite on push; coverage on all but Architecture.Tests (the Coverlet↔purity gotcha); OpenAPI drift gate in `contract.yml`. *Done (frontend):* `ci.yml` runs typecheck+lint+Vitest+build, the `types.ts` drift gate (FE-2), and the bundle scan (FE-16); `security.yml` runs gitleaks/semgrep/npm-audit. *Blocked by plan:* branch-protection "required checks" is unavailable on the free private-repo plan - the workflows provide the enforcement mechanism.

---

## Phase 9 - Resilience: resource-limit fallback + unmeasurable state ✅ *(ADR-0013, architecture-council reviewed)*
- ✅ **RES-1** In-adapter reduced-query fallback on `RESOURCE_LIMITS_EXCEEDED` (DR-005). - *Satisfies:* FR-040, DR-005, SEC-003/006/011/014. *Done:* `GitHubGraphQlClient` captures `now` once, adds a 12-month `$from`/`$to` window (ADR-0006), and on a `data`-null all-`RESOURCE_LIMITS_EXCEEDED` rejection issues one reduced query (`ProfileByLoginReduced.graphql`, a separate embedded constant). The 2nd call reserves its **own** `GitHubBudget` slot (SEC-003); the path is fail-closed + terminal; it logs one event keyed on the login **hash** (SEC-010). *Tests:* `GitHubGraphQlClientTests` (fallback success / terminal loop-safety / budget-refusal), `GitHubResponseMapperTests` (`IsResourceLimited` fail-closed + reduced mapping), `GitHubGraphQlRequestTests` (reduced doc is a distinct constant).
- ✅ **RES-2** "Unmeasurable"/"partial" ability state through the derivation + wire (FR-017/018/024). - *Satisfies:* FR-017/018/024, FR-030, Const. IV. *Done:* `ProfileSnapshot.EngagementUnmeasurable` (authoritative flag); `AbilityScoreCalculator` → WIS unmeasurable (excluded from class/rank), CON age-only partial; `ClassAssigner` takes max over **measurable** abilities only; honest `AbilityExplanation`; additive `AbilityScoreDto.{unmeasurable,partial}` (no version bump, no OpenAPI v2). *Tests:* `UnmeasurableDerivationTests` (authoritative flag / class exclusion / honest text / determinism / monotonicity) + 5 golden fixtures (mega-account, 10k-vs-100k differentiation, CON age-only, tie-among-measurable).
- ✅ **RES-3** Frontend presentation of the flags (FR-017/018, thin presenter). - *Done (frontend):* `guard.ts` parses the optional booleans (fail-closed on wrong type); `AbilityScoreCard` renders ∞ + a "Beyond Measure" badge (accessible label) and a "Partial measure" marker; `CharacterSheet` shows a sheet-level "⚡ Beyond Measure" badge; CSS-class-only styling (SEC-018). *Tests:* `AbilityScoreCard.test`, `CharacterSheet.test`, `guard.test`.

---

## Phase 10 - Cmax calibration ✅
- ✅ **CAL-1** Empirically calibrate the `Cmax` ceilings from real active developers (FR-014). - *Done:* sampled active devs via the public Events firehose, filtered out bots (superhuman commit counts) + throwaways (<180d) + non-users (~68% of the raw firehose), n=44 clean. **Finding:** median=11 is mathematically incompatible with the log curve on real heavy-tailed data → **anchored for spread** instead (everyday metrics sit above the floor; stars/followers anchor a high percentile). New `Cmax` set + `CalibrationVersion` `v0-uncalibrated`→`v1-pilot`.
- ✅ **CAL-2** Widen the sample and firm the ceilings (FR-014). - *Done:* built a reusable sampler (`scripts/calibrate/calibrate.py`) - polite, rate-limit-aware, mirrors `GitHubResponseMapper`'s metric math - and sampled **n=490** active devs, dropping ~10 automation accounts caught in the achievement tails. Anchored each unbounded ceiling at **p95 → score ~19**; made **account age + longest streak physically-bounded hard caps** (GitHub's age; the 1-year window), fixing the previously-unreachable top tiers. `CalibrationVersion` `v1-pilot`→**`v2-firehose`**; added the `UPDATE_GOLDEN=1` regenerator; golden fixtures regenerated (the WIS/DEX tie-break snapshot re-crafted so it still ties under v2); `CalibrationTableTests`/`UnmeasurableDerivationTests` + FR-014 updated. 189 tests green.

---

## Deferred (by design)
- **Deployment** - host choice + TLS termination; not scoped until the app works (plan §9, security §9).

## Recurring
- **SEC-T-14** Threat-model pass - re-run the security review, append a dated row to `security.md §10`, re-confirm every `SEC-nnn` status, re-check §9 residual risks vs current deploy topology, file tasks for new gaps. - *Controls:* all SEC-*. Cadence: each milestone + pre-release.

## Traceability
Every task cites its IDs above. Reverse-map: grep a requirement ID across this file to find its implementing task(s); grep the ID in test traits to find its proof. `SEC-nnn` definitions live in `security.md §7a`.
