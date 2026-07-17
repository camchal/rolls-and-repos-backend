# Decisions Register (ADRs)

Architecture Decision Records for Rolls & Repos. Each significant, boundary-
shaping decision gets a short ADR (context → decision → consequences). This
register also lists the "adopted defaults" — decisions that were obvious enough
not to need a full ADR — so nothing from the design questionnaire is lost.

**Format:** `NNNN-kebab-title.md`. Status is Accepted unless noted. Supersede,
don't rewrite: a reversed decision gets a new ADR that marks the old one
Superseded.

## Significant decisions (full ADRs)
| ADR | Decision | Tag |
|-----|----------|-----|
| [0001](0001-clean-architecture.md) | Clean Architecture, 4 layers, dependency rule inward | maintainability |
| [0002](0002-no-end-user-auth.md) | No end-user authentication — anonymous app; only a server-side service token | security |
| [0003](0003-identity-anchored-on-numeric-id.md) | Anchor identity/seed/cache/blocklist on the immutable GitHub numeric id | security |
| [0004](0004-result-type-error-handling.md) | Handler returns a result type; HTTP mapping only in the Api layer | maintainability |
| [0005](0005-refuse-non-user-accounts.md) | Refuse Organization/bot accounts kindly | correctness |
| [0006](0006-time-free-domain.md) | Domain is time-free; Infrastructure pre-computes age/window | correctness |
| [0007](0007-two-layer-rate-limiting.md) | Per-IP limit + global GitHub-budget guard | security |
| [0008](0008-fine-grained-pat.md) | Fine-grained, public-read PAT as the service token | security |
| [0009](0009-enforce-dependency-rule-with-tests.md) | Enforce the dependency rule with a NetArchTest suite | maintainability |
| [0010](0010-no-mediatr-direct-di.md) | No MediatR — inject the handler directly | simplicity |
| [0011](0011-rank-score-look-separation.md) | Separate Score / Rank / Look; backend emits only tierIndex | maintainability |
| [0012](0012-blocklist-authoritative-on-resolved-id.md) | Cache by login; blocklist by numeric id, authoritative on the resolved identity | security |
| [0013](0013-resource-limit-fallback-and-unmeasurable-state.md) | Resource-limit reduced-query fallback + the "unmeasurable"/"partial" ability state | correctness |

## Adopted defaults (no ADR needed — the recommendation was obvious)
- **Rounding:** `MidpointRounding.AwayFromZero`, stated once in `Normalizer`.
- **Blend math:** blend continuous `f(v)` values, then round once (CON + Level).
- **Zero/null floors:** explicit per-metric table, each `null → 0 → score 3`, each with a golden fixture.
- **Monotonicity property test:** more of a driving metric never lowers a score.
- **Calibration versioning:** stamp `calibrationVersion` on every sheet.
- **Mapping:** hand-written `ToDto`/`ToSnapshot`; no AutoMapper. Each mapping owned by the layer that introduces the target shape.
- **Validation:** GitHub username regex at the Api edge; parameterized GraphQL (never string-concat).
- **Secrets:** user-secrets (dev) / env var (prod); never in appsettings or the client bundle.
- **Transport:** HTTPS + HSTS; TLS terminated by the host.
- **CORS:** explicit origin allowlist from config; no credentials.
- **Cache:** `IMemoryCache`, 30-min TTL, `SizeLimit` + entry cap, keyed by normalized login (the numeric id travels inside the cached DTO — ADR-0012).
- **Resilience:** Polly — retry only 5xx/429, honor `Retry-After`, cap attempts, add timeout + circuit breaker; never retry 404.
- **Partial GitHub data:** map missing fields to the fair floor + a `partial` flag; 503 only on total upstream failure.
- **Async:** `CancellationToken` on all IO ports/handler; Domain stays synchronous.
- **Logging:** structured operational fields only (status, latency, cache-hit, quota-remaining) — never username cleartext or payloads; plus a `/health` endpoint.
- **Contract:** commit generated `types.ts`; CI regenerates from OpenAPI and fails on diff. Additive-only DTO changes, no version segment yet.
- **DTO home:** stays in Application; no separate Contracts project.
- **Frontend:** thin presenter — TanStack Query for server state, no Redux, no derivation in the browser.
- **Supply chain:** commit lockfiles; run `dotnet list package --vulnerable` + `npm audit` in CI (non-blocking).
- **Deployment:** deferred — requirements noted (TLS, server-side token), host chosen closer to ship.

## Deferred / open
- **Cmax calibration** — placeholder ceilings until sampled (~150 profiles); tracked in requirements.md.
- **Deployment host** — decide near ship time.
