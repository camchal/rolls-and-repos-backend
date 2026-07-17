# Security & Threat Model — Rolls & Repos

**Status:** Living document · **Pass:** 3 · **Date:** 2026-07-16 · **Constitution:** v1.0.0

This is a **living threat model**, revisited every security pass (log at the
bottom). It is deliberately design-time: no code exists yet, so almost nothing
is truly "Mitigated" — it is *designed* to be. Statuses:

- **Mitigated** — the architecture removes the risk (e.g. a class that can't exist given ADR-0002).
- **Partial** — a requirement/ADR mandates the control; it must be *verified* when built.
- **TODO** — not yet specified; needs a requirement or a build task.
- **N/A** — structurally absent.

---

## 1. System & trust boundaries

```
   [ Browser / SPA ]  ──(A)──►  [ Our .NET API ]  ──(B)──►  [ GitHub GraphQL ]
     anonymous               holds the PAT,              untrusted response (C)
     no secrets              30-min in-mem cache
```
- **(A) Public internet → our API.** Anonymous, unauthenticated, one `GET`.
- **(B) Our API → GitHub.** Authenticated egress with one fine-grained PAT (ADR-0008). TLS.
- **(C) GitHub's response is untrusted input** — subject-controlled fields (`name`, `avatarUrl`, repo-derived text) are attacker-influenceable.

No database, no PII persistence (NFR-003), no end-user auth (ADR-0002).

## 2. What's deliberately NOT a risk here (the anonymous-design dividend)
Because there are no accounts, cookies, sessions, or client secrets (ADR-0002,
NFR-009), whole OWASP classes are structurally absent — this is a security
*feature*, not a gap:
- **CSRF** — no cookies, no state-changing requests (one idempotent GET). N/A.
- **Session hijacking/fixation** — no sessions exist. N/A.
- **Client credential/token theft** — the PAT never reaches the browser; nothing in the bundle or `localStorage` to steal (NFR-002). N/A.
- **IDOR / privilege escalation** — no accounts, roles, or per-user resources. N/A.

## 3. The real risks (priority order, synthesized across all four passes)
1. **Injection into the GitHub GraphQL query** (OWASP A03) — the username must travel as a GraphQL *variable*, never string-interpolated.
2. **Shared-token abuse / DoS** (A04) — one public endpoint spends one finite token budget; needs the two-layer guard.
3. **XSS via GitHub-supplied strings & the avatar URL** (A03 frontend) — subject-controlled `name`/`avatarUrl` rendered in the DOM.
4. **Dependency / build supply-chain** (A06/A08) — the npm tree is the largest single surface.
5. **PAT secret handling** (A02) — the one high-value secret.
6. **Latent SSRF** (A10) — only if the backend ever proxies a GitHub-supplied URL (it must not).

---

## 4. OWASP Top 10 (2021) — mapping

| # | Category | Applies | Our exposure (concrete) | Control | Status |
|---|----------|---------|-------------------------|---------|--------|
| A01 | Broken Access Control | Partial | The only access rule is the opt-out **blocklist**; wrong ordering or login-keying lets a blocked subject be served | Check blocklist **first**, keyed on numeric id (FR-006, ADR-0003, NFR-004); CORS allowlist (NFR-011) | Partial |
| A02 | Cryptographic Failures | Minimal | PAT leaking to `appsettings`/logs/bundle; `Authorization` header over plaintext HTTP | Secrets via env/user-secrets only (NFR-002, ADR-0008); HTTPS+HSTS (NFR-011); no store to encrypt (NFR-003) | Partial |
| A03 | **Injection** | **Yes** | GraphQL variable injection; cache-key poisoning; DOM XSS via GitHub strings | Username as GraphQL **variable**; FR-004 regex at edge; React JSX escaping; no `dangerouslySetInnerHTML` | Partial |
| A04 | **Insecure Design** | Partial | Public endpoint spending one shared finite token budget = designed-in DoS | Two-layer rate limit + **global budget guard** (ADR-0007, NFR-010); cache caps (NFR-003); fair floor (Const. IV) | Partial |
| A05 | Security Misconfiguration | Yes | Over-permissive CORS; missing HSTS; leaked 500 stack traces; Swagger in prod | Explicit CORS allowlist; HSTS; generic ProblemDetails 500s; lock OpenAPI in prod | Partial |
| A06 | **Vulnerable Components** | **Yes** | npm/NuGet transitive CVEs; the frontend tree is the biggest surface | Vuln-scan **gate** in CI; minimal deps (plan §9); pin + lockfiles | TODO |
| A07 | Auth Failures | Minimal | No end-user auth exists (ADR-0002); abuse can't tie to a principal → handled by rate limiting | Anonymous by design; abuse control via ADR-0007 | N/A |
| A08 | Integrity Failures | Partial | Build supply-chain (compromised npm dep → poisoned bundle); trusting GitHub's payload | `npm ci`/locked restore; strict DTO mapping at Infra edge (arch §4); no `BinaryFormatter` | Partial |
| A09 | Logging/Monitoring | Yes | Under-log → abuse unseen; over-log → username/PAT in logs = de-facto PII store | Operational fields only, no username cleartext/payloads (NFR-012); log rate-limit/budget events; `/health` | Partial |
| A10 | **SSRF** | **Yes** | Fixed GitHub endpoint must never be user-derived; `avatarUrl` as SSRF (if backend fetches) or XSS (frontend) | GraphQL URL is a constant; **backend never fetches avatars**; frontend `https:`-only avatar scheme check + CSP | Partial |

## 5. Backend (.NET) controls

| Concern | Sev | Control (prefer first-party) | Status |
|---------|-----|------------------------------|--------|
| GraphQL variable injection | HIGH | Login only as `$login` variable; `.graphql` doc is a constant; STJ-escaped body | Partial |
| PAT secret management | HIGH | user-secrets/env only; never in `appsettings`/logs/ProblemDetails; **fail-fast if missing** | Partial |
| Rate-limiter + budget guard | HIGH | Built-in `RateLimiter` per-IP + atomic (`Interlocked`) global outbound-budget token bucket; degrade to cache/503 | Partial |
| Client-IP trust behind proxy | MED | Configured `ForwardedHeaders` allowlist — or per-IP limiting + PII-safe logging both silently break | TODO |
| Cache as memory-DoS | MED | `MemoryCacheOptions.SizeLimit` + per-entry `Size` + entry cap + 30-min TTL (NFR-003) | Partial |
| STJ deserialization limits | MED | Bounded `MaxDepth`; `HttpClient.MaxResponseContentBufferSize`; handle `errors[]`; no polymorphic `$type` | Partial |
| Error-detail leakage | MED | `AddProblemDetails()` + `UseExceptionHandler`; dev exception page only in Development; fixed friendly 404/503 strings | Partial |
| HTTPS/HSTS | MED | `UseHttpsRedirection()` + `UseHsts()`; TLS at platform | Partial |
| CORS | MED | Explicit config allowlist, **no** `AllowCredentials()` | Partial |
| Logging without PII | MED | Structured operational fields; key on id/hash not login; never log headers/bodies | Partial |
| `HttpClient` hardening | MED | Typed client via `IHttpClientFactory`; timeout; `PooledConnectionLifetime`; retries **5xx/429 only**, honor `Retry-After`, never retry 404 (NFR-008) | Partial |
| ReDoS at FR-004 regex | MED | Anchored linear pattern, `RegexOptions.Compiled` + `matchTimeout`; length-cap before match | Partial |
| Dependency scanning | MED | `dotnet list package --vulnerable --include-transitive` gate; `NuGetAudit` on | TODO |
| SSRF via avatar (future) | LOW | Backend does **not** fetch avatars (design). If ever added: https-only, host allowlist, block private IPs, no redirects | Mitigated (watch) |

## 6. Frontend (React) controls

| Concern | Sev | Control (prefer built-ins, no new deps) | Status |
|---------|-----|------------------------------------------|--------|
| XSS via `name`/`explanation` | HIGH | JSX text nodes only; **ban `dangerouslySetInnerHTML`** via `react/no-danger` lint; test a `<script>`-laden name renders inert | Mitigated (FE-1/9/15) |
| Avatar/link URL injection | HIGH | `safeUrl()` util (built-in `URL`): allow `https:` only, pin avatar host to `*.githubusercontent.com`; placeholder on fail; never build `href` from raw API fields | Mitigated (FE-3/11) |
| No Content-Security-Policy | MED | Strict prod CSP: `default-src 'self'; img-src 'self' https://*.githubusercontent.com; connect-src 'self' <api>; base-uri 'none'; object-src 'none'; frame-ancestors 'none'` | Mitigated (FE-13) |
| **CSP × rank theme (ADR-0011)** | MED | Deliver tier look via **stylesheet classes / CSS custom properties, NOT inline `style=`** — so CSP stays `style-src 'self'` without `unsafe-inline` | Mitigated (FE-8/13, `react/forbid-dom-props`) |
| Secret leak into Vite bundle | MED | Only non-secret `VITE_`-prefixed config; CI greps built bundle for `ghp_`/`github_pat_`; no prod source maps | Mitigated (FE-16) |
| Username path injection | MED | Client-side same regex + `encodeURIComponent()` when building the path | Mitigated (FE-4/7) |
| Unsafe error/response handling | MED | TanStack Query owns states; render backend messages as **text**; runtime shape-guard on the 200 body → friendly error, never a crash (FR-040) | Mitigated (FE-5/6) |
| npm supply-chain | MED | Lockfile + `npm ci` + `npm audit` gate; reject single-function deps per §7 | Mitigated (FE-1/16, security.yml) |
| Clickjacking (SharePage) | LOW | `frame-ancestors 'none'` (folded into CSP) | Mitigated (FE-13, `_headers`) |
| Visitor-IP leak to avatar CDN | LOW | `referrerpolicy="no-referrer"` + `loading="lazy"` on avatar `<img>` | Mitigated (FE-11) |

## 7. Dependency governance & minimalism

**Verdict from the audit: the stack is already near-minimal — zero packages need
replacing.** The backend runtime is almost entirely first-party BCL; every
third-party package is core infrastructure or test/build-only.

**The "single-function → write a util" rule** fires only when *all* hold:
- We use effectively one function / one narrow feature, **and**
- We could reimplement it correctly in **< ~50 lines** we'll own and test, **and**
- It is **not** security-sensitive (crypto, TLS, JSON/HTML parsing, auth) and not a correctness-critical state machine.

**Hard exclusion — never hand-roll core infrastructure:** React, `System.Text.Json`,
the HTTP/resilience stack, the framework `RateLimiter`, `IMemoryCache`.
Reimplementing these is *more* attack surface, not less. The rule targets
trivial left-pad-style packages, not the runtime we build on.

**Current inventory:** all **KEEP** except three **WATCH** (do one non-trivial job,
hand-rolling would add risk): `NetArchTest` (one assertion, test-only),
`TanStack Query` (currently one query but provides the fetch/cache/retry/state
machine), `openapi-typescript` (build-only contract type-gen).

**Governance (CI-enforced):**
- Commit lockfiles; restore in locked mode (`npm ci`, `dotnet restore --locked-mode`); lockfile diffs reviewed like code.
- Vuln scan is a **gate**, not advisory: **High/Critical fails the build**; Low/Moderate triaged. Documented, dated waiver path for a High/Critical with no fix.
- New dependency checklist: <50-line util test · transitive count · maintenance/health · provenance · runtime-vs-build footprint · not on the rejected list (plan §9). Record new runtime deps with a one-line rationale.
- Own your transitive graph: pin/override unfixed transitive CVEs (npm `overrides`, NuGet pin); if a parent keeps dragging in a bad subtree, replace the parent.
- Batched scheduled update PRs for routine bumps; security fixes out-of-band.

---

## 7a. Security Control Register (SEC-nnn)

Stable IDs for the controls above, so build tasks and tests can cite them like
any requirement. Structurally-absent classes (CSRF, sessions, token theft, IDOR
— §2) get no ID: nothing to build.

| SEC | Control | Layer | Sev |
|-----|---------|-------|-----|
| SEC-001 | Username only as GraphQL `$login` variable; `.graphql` doc constant; STJ-escaped body (no interpolation) | infra | HIGH |
| SEC-002 | PAT from user-secrets/env only; never in appsettings/logs/ProblemDetails/bundle; fail-fast if missing | infra+api | HIGH |
| SEC-003 | Per-IP `RateLimiter` + atomic global outbound-budget bucket; degrade to cache-or-503. The DR-005 reduced-query fallback reserves its **own** budget slot (in-client `TryAcquire` before the 2nd call), so the fallback cannot bypass the ceiling (ADR-0013) | api+infra | HIGH |
| SEC-004 | `ForwardedHeaders` allowlist so real client IP resolves behind proxy/CDN | api | MED |
| SEC-005 | Cache `SizeLimit` + per-entry `Size` + entry cap + 30-min TTL (memory-DoS) | infra | MED |
| SEC-006 | STJ bounded `MaxDepth`; no polymorphic `$type`; handle GraphQL `errors[]` — branch on error **type** fail-closed: only a `data`-null, all-`RESOURCE_LIMITS_EXCEEDED` rejection triggers the reduced-query fallback (DR-005), which is **terminal** (never re-falls back); any mixed/other/unknown `errors[]` → Unavailable | infra | MED |
| SEC-007 | `AddProblemDetails()`; dev exception page Development-only; generic 404/503/500, no leak | api | MED |
| SEC-008 | `UseHttpsRedirection()` + `UseHsts()` | api | MED |
| SEC-009 | Explicit CORS origin allowlist, no `AllowCredentials()` | api | MED |
| SEC-010 | Structured operational logs only; key on id/hash not login; never log headers/bodies/token | infra+api | MED |
| SEC-011 | Typed `HttpClient` via factory; timeout; `MaxResponseContentBufferSize`; retry 5xx/429 only, honor `Retry-After`, never 404 | infra | MED |
| SEC-012 | FR-004 regex at edge, anchored + `Compiled` + `matchTimeout`, length-cap before match (ReDoS-safe); 400 pre-upstream | api+app | MED |
| SEC-013 | Backend SCA gate (`dotnet list package --vulnerable` + `NuGetAudit`), High/Critical fails — *CI done* | ci | MED |
| SEC-014 | Backend never fetches GitHub URLs (avatars); GraphQL endpoint constant — SSRF designed out | infra | LOW |
| SEC-015 | JSX text nodes only; ban `dangerouslySetInnerHTML` via `react/no-danger` | frontend | HIGH |
| SEC-016 | `safeUrl()` (built-in `URL`): https-only, avatar host pinned to `*.githubusercontent.com`, placeholder on fail | frontend | HIGH |
| SEC-017 | Strict prod CSP (`default-src 'self'`, pinned `img-src`, `frame-ancestors 'none'`, `base-uri 'none'`, `object-src 'none'`) | frontend | MED |
| SEC-018 | Rank/tier theme via CSS classes/custom properties, not inline `style=` (keeps CSP without `unsafe-inline`) | frontend | MED |
| SEC-019 | Only non-secret `VITE_` config bundled; no prod source maps; CI greps bundle for token patterns | frontend+ci | MED |
| SEC-020 | Client-side FR-004 regex + `encodeURIComponent()` when building the path | frontend | MED |
| SEC-021 | Runtime shape-guard on 200 body → friendly error, never crash; backend messages rendered as text | frontend | MED |
| SEC-022 | Frontend SCA gate (`npm ci` + `npm audit`), High/Critical fails — *CI done* | ci | MED |
| SEC-023 | Clickjacking: `frame-ancestors 'none'` on SharePage (folded into CSP) | frontend | LOW |
| SEC-024 | `referrerpolicy="no-referrer"` + `loading="lazy"` on avatar `<img>` | frontend | LOW |
| SEC-025 | Opt-out blocklist keyed on numeric id (not login); first gate on the resolved identity, authoritative even over a warm cache hit — rename can't evade (ADR-0012) | app | HIGH |
| SEC-026 | OpenAPI/Swagger disabled/locked in Production | api | MED |

## 8. Action items from Pass 1 (feed into requirements & tasks)
1. **[Doc reconciled]** Cache-key precision — the rendered sheet is looked up by **normalized login** (so warm requests skip GitHub); the determinism seed and blocklist bind to the **numeric id**. NFR-003 + ADR-0003 updated this pass.
2. **New frontend requirements to add:** ban `dangerouslySetInnerHTML` (lint-enforced); `safeUrl()` https-only avatar/link validation; strict prod CSP incl. `frame-ancestors 'none'`; rank theme via classes not inline `style`; `encodeURIComponent` + client-side regex; `referrerpolicy="no-referrer"` on avatar; runtime response-shape guard.
3. **New backend requirements to add:** username as GraphQL variable (explicit); STJ `MaxDepth` + response size cap; ProblemDetails + no dev exception page in prod; `ForwardedHeaders` allowlist; fail-fast on missing PAT; budget-guard thread-safety.
4. **Upgrade NFR-008/deps:** vuln scan from non-blocking → **build gate**; `npm ci`/locked restore.
5. **Confirm:** OpenAPI locked/disabled in production.

## 9. Residual risks to revisit next pass
- **Client-IP trust behind a CDN/WAF** — limiter + PII-safe logging both depend on resolving the real client IP; revisit when deploy topology is chosen.
- **Budget-guard concurrency & multi-node** — in-memory bucket is per-process; horizontal scaling multiplies real GitHub spend past NFR-008. Revisit at the Redis-swap point. **The DR-005 fallback adds a 2× amplification factor:** a hyper-active account admitted on a cache miss can cost two outbound calls (both budget-accounted), so size the eventual Redis ceiling for it. The fallback *rate* is logged (SEC-010) as the leading indicator of an A04 amplification attempt against known mega-accounts.
- **Profile enumeration / scraping** — even rate-limited, the endpoint is a public profile→character oracle; the opt-out blocklist is the only subject control. To keep the opt-out from *itself* becoming an oracle, a **Blocked** outcome returns the same generic 404 as a nonexistent user (BE-11) — the endpoint can't be used to confirm that a specific account exists and has opted out. (Organizations/bots get a distinct "personal profiles only" 404 — they have no privacy interest.)
- **GitHub as untrusted upstream** — model assumes GitHub returns well-formed data; revisit cert pinning if threat level rises.
- **Future avatar/image proxy** — the biggest latent SSRF/DoS surface; any backend fetch of a GitHub URL must re-open this model.
- **Markdown/rich-text rendering** — if a bio/README is ever rendered as HTML, re-open XSS; that is the one case that justifies DOMPurify, and only with CSP already in place.

## 10. Threat-model pass log
| Pass | Date | Scope | Notes |
|------|------|-------|-------|
| 1 | 2026-07-15 | OWASP Top 10 · React · .NET · dependency minimalism | Initial model. Found cache-key doc inconsistency (reconciled). Biggest real risks: GraphQL injection, token-budget DoS, GitHub-string XSS, npm supply-chain. |
| 2 | 2026-07-16 | Phase 5b API hardening (BE-14..17, SEC-T-1/4/5/7/8) | Implemented rate-limiting, transport/CORS, logging, OpenAPI. **Found & fixed an `X-Forwarded-For` footgun (SEC-004):** clearing both `KnownProxies` and `KnownIPNetworks` makes ASP.NET's ForwardedHeaders trust *all* proxies — now `X-Forwarded-*` is honoured only when a proxy allowlist is configured, else ignored. Pinned transitive `Microsoft.OpenApi` off 2.0.0 → 2.7.5 (GHSA-v5pm-xwqc-g5wc / NU1903), keeping the audit gate green. |
| 3 | 2026-07-16 | Phase 7 frontend build (FE-1..16) — all frontend controls SEC-015..024 | Implemented + tested every frontend control: `react/no-danger` + `react/forbid-dom-props` (no raw HTML, no inline style) fail the build; `safeUrl()` https+CDN pin; strict CSP via build-time `<meta>` + generated `_headers` (frame-ancestors is header-only); `encodeURIComponent` path + client regex; runtime shape guard; hardened avatar; bundle scan (no maps/tokens) + `npm audit` gate. §6 statuses → Mitigated. **New residual risks (§9):** (a) `frame-ancestors`/CSP header delivery depends on the host honouring `_headers` (Cloudflare Pages/Netlify format) — a different host must set the header at the platform; (b) the vendored `openapi.v1.json` is refreshed manually via `sync-contract.sh` (frontend CI is hermetic and can't reach the backend repo) — cross-repo contract drift is caught only when synced. No High/Critical deps (0 npm audit findings). |
| 4 | 2026-07-17 | Resource-limit fallback + "unmeasurable" state (ADR-0013; DR-005; FR-017/018/024) — architecture-council review (Clean-Arch / Security / Domain seats) | Hyper-active accounts (bagder/mitchellh) return HTTP 200 + `RESOURCE_LIMITS_EXCEEDED` with null data; the old mapper mis-served this **permanent** condition as a retryable 503. Added an in-adapter reduced-query fallback and an "unmeasurable"/"partial" ability state. **Council-required security changes landed:** the fallback's 2nd outbound call reserves its **own** budget slot (SEC-003 — closes the A04 amplification hole, verified by a budget-refusal test); `errors[]` handling now branches on error type **fail-closed** and the fallback is **terminal** (loop-safety test); the reduced query is a **separate constant embedded document** with `$login` still bound and server-computed `$from`/`$to` variables (SEC-001/014); size/depth caps unchanged and still apply to the smaller reduced body (SEC-011); the fallback emits one structured log keyed on the **login hash** only — never login/PAT/body/raw `errors[]` message (SEC-010). **New residual (§9):** 2× per-node outbound-spend amplification for mega-accounts; fallback rate is the alert signal. |
