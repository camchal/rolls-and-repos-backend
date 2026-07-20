# Security & Threat Model - Rolls & Repos

**Status:** Living document · **Pass:** 5 · **Date:** 2026-07-19 · **Constitution:** v1.0.0

This is a **living threat model**, revisited every security pass (log at the
bottom). It began design-time (Passes 1–4) but the backend and frontend are now
**fully built, tested, and containerized** for Cloud Run - so the controls below
are, in most cases, *implemented and verified by a named test*, not merely
designed. Statuses:

- **Mitigated** - either the architecture removes the risk (a class that can't exist given ADR-0002), *or* the control is implemented **and** covered by a cited test (`SEC-T-*`/`QA-*`) or CI gate.
- **Partial** - mandated by a requirement/ADR and implemented, but the verification is indirect or the control depends on a per-deploy setting (e.g. ForwardedHeaders hops).
- **TODO** - designed/mandated but not yet fully landed.
- **N/A** - structurally absent.

---

## 1. System & trust boundaries

```
   [ Browser / SPA ]  ──(A)──►  [ Our .NET API ]  ──(B)──►  [ GitHub GraphQL ]
     anonymous               holds the PAT,              untrusted response (C)
     no secrets              30-min in-mem cache
```
- **(A) Public internet → our API.** Anonymous, unauthenticated, one `GET`.
- **(B) Our API → GitHub.** Authenticated egress with one fine-grained PAT (ADR-0008). TLS.
- **(C) GitHub's response is untrusted input** - subject-controlled fields (`name`, `avatarUrl`, repo-derived text) are attacker-influenceable.

No database, no PII persistence (NFR-003), no end-user auth (ADR-0002).

## 2. What's deliberately NOT a risk here (the anonymous-design dividend)
Because there are no accounts, cookies, sessions, or client secrets (ADR-0002,
NFR-009), whole OWASP classes are structurally absent - this is a security
*feature*, not a gap:
- **CSRF** - no cookies, no state-changing requests (one idempotent GET). N/A.
- **Session hijacking/fixation** - no sessions exist. N/A.
- **Client credential/token theft** - the PAT never reaches the browser; nothing in the bundle or `localStorage` to steal (NFR-002). N/A.
- **IDOR / privilege escalation** - no accounts, roles, or per-user resources. N/A.

## 3. The real risks (priority order, synthesized across all four passes)
1. **Injection into the GitHub GraphQL query** (OWASP A03) - the username must travel as a GraphQL *variable*, never string-interpolated.
2. **Shared-token abuse / DoS** (A04) - one public endpoint spends one finite token budget; needs the two-layer guard.
3. **XSS via GitHub-supplied strings & the avatar URL** (A03 frontend) - subject-controlled `name`/`avatarUrl` rendered in the DOM.
4. **Dependency / build supply-chain** (A06/A08) - the npm tree is the largest single surface.
5. **PAT secret handling** (A02) - the one high-value secret.
6. **Latent SSRF** (A10) - only if the backend ever proxies a GitHub-supplied URL (it must not).

---

## 4. OWASP Top 10 (2021) - mapping

| # | Category | Applies | Our exposure (concrete) | Control | Status |
|---|----------|---------|-------------------------|---------|--------|
| A01 | Broken Access Control | Partial | The only access rule is the opt-out **blocklist**; wrong ordering or login-keying lets a blocked subject be served | Check blocklist **first**, keyed on numeric id (FR-006, ADR-0003, NFR-004); CORS allowlist (NFR-011) | Mitigated (SEC-T-9, SEC-T-8) |
| A02 | Cryptographic Failures | Minimal | PAT leaking to `appsettings`/logs/bundle; `Authorization` header over plaintext HTTP | Secrets via env/user-secrets only (NFR-002, ADR-0008); HTTPS+HSTS (NFR-011); no store to encrypt (NFR-003) | Mitigated (SEC-T-1, SEC-T-8) |
| A03 | **Injection** | **Yes** | GraphQL variable injection; cache-key poisoning; DOM XSS via GitHub strings | Username as GraphQL **variable**; FR-004 regex at edge; React JSX escaping; no `dangerouslySetInnerHTML` | Mitigated (SEC-T-2, SEC-T-3, FE-1/9/15) |
| A04 | **Insecure Design** | Partial | Public endpoint spending one shared finite token budget = designed-in DoS | Two-layer rate limit + **global budget guard** (ADR-0007, NFR-010); cache caps (NFR-003); fair floor (Const. IV) | Mitigated (SEC-T-4, RateLimitTests, loadtest scenarios C/D) |
| A05 | Security Misconfiguration | Yes | Over-permissive CORS; missing HSTS; leaked 500 stack traces; Swagger in prod | Explicit CORS allowlist; HSTS; generic ProblemDetails 500s; lock OpenAPI in prod | Mitigated (SEC-T-8, SEC-007, SEC-T-7) |
| A06 | **Vulnerable Components** | **Yes** | npm/NuGet transitive CVEs; the frontend tree is the biggest surface; the container base image adds an OS-package surface | Vuln-scan **gate** in CI (npm + NuGet, both live); minimal deps (plan §9); pin + lockfiles. **Landed this pass:** digest-pinned base images + Dependabot `docker` + Trivy `fs`/`config` gate (§11) | Mitigated (security.yml `sca` + `container` gates; Dockerfile digest pins) |
| A07 | Auth Failures | Minimal | No end-user auth exists (ADR-0002); abuse can't tie to a principal → handled by rate limiting | Anonymous by design; abuse control via ADR-0007 | N/A |
| A08 | Integrity Failures | Partial | Build supply-chain (compromised npm dep → poisoned bundle / poisoned base image); trusting GitHub's payload | `npm ci`/locked restore; strict DTO mapping at Infra edge (arch §4); no `BinaryFormatter`; **landed this pass:** digest-pinned Dockerfile base images (§11). Residual: no TLS cert-pinning of the GitHub upstream (§9) | Mitigated (Dockerfile digest pins; strict DTO mapping) |
| A09 | Logging/Monitoring | Yes | Under-log → abuse unseen; over-log → username/PAT in logs = de-facto PII store | Operational fields only, no username cleartext/payloads (NFR-012); log rate-limit/budget events; `/health` | Mitigated (SEC-T-1) |
| A10 | **SSRF** | **Yes** | Fixed GitHub endpoint must never be user-derived; `avatarUrl` as SSRF (if backend fetches) or XSS (frontend) | GraphQL URL is a constant; **backend never fetches avatars**; frontend `https:`-only avatar scheme check + CSP | Mitigated (SEC-014 by design, FE-3/11) |

## 5. Backend (.NET) controls

| Concern | Sev | Control (prefer first-party) | Status |
|---------|-----|------------------------------|--------|
| GraphQL variable injection | HIGH | Login only as `$login` variable; `.graphql` doc is a constant; STJ-escaped body | Mitigated (SEC-T-2) |
| PAT secret management | HIGH | user-secrets/env only; never in `appsettings`/logs/ProblemDetails; **fail-fast if missing** | Mitigated (SEC-T-1, SEC-002 fail-fast test) |
| Rate-limiter + budget guard | HIGH | Built-in `RateLimiter` per-IP + atomic (`Interlocked`) global outbound-budget token bucket; degrade to cache/503 | Mitigated (SEC-T-4, RateLimitTests, loadtest C/D) |
| Client-IP trust behind proxy | MED | Configured `ForwardedHeaders` allowlist / `TrustedProxyHops` - or per-IP limiting + PII-safe logging both silently break | Partial (impl. in Program.cs + ForwardedHeadersConfig; spoof-ignored path in RateLimitTests; correct hop count is a **per-deploy** setting - §11) |
| Cache as memory-DoS | MED | `MemoryCacheOptions.SizeLimit` + per-entry `Size` + entry cap + 30-min TTL (NFR-003) | Mitigated (SEC-005, SEC-T-8, TTL tests) |
| STJ deserialization limits | MED | Bounded `MaxDepth`; `HttpClient.MaxResponseContentBufferSize`; handle `errors[]`; no polymorphic `$type` | Mitigated (SEC-T-6) |
| Error-detail leakage | MED | `AddProblemDetails()` + `UseExceptionHandler`; dev exception page only in Development; fixed friendly 404/503 strings | Mitigated (SEC-007, QA-8) |
| HTTPS/HSTS | MED | `UseHttpsRedirection()` + `UseHsts()`; TLS at platform | Mitigated (SEC-T-8) |
| CORS | MED | Explicit config allowlist, **no** `AllowCredentials()` | Mitigated (SEC-T-8) |
| Logging without PII | MED | Structured operational fields; key on id/hash not login; never log headers/bodies | Mitigated (SEC-T-1) |
| `HttpClient` hardening | MED | Typed client via `IHttpClientFactory`; timeout; `MaxResponseContentBufferSize`; retries **5xx/429 only**, honor `Retry-After`, never retry 404 (NFR-008) | Mitigated (BE-7 client tests, SEC-T-13) |
| ReDoS at FR-004 regex | MED | Anchored linear pattern, `RegexOptions.Compiled` + `matchTimeout`; length-cap before match | Mitigated (SEC-T-3) |
| Dependency scanning | MED | `dotnet list package --vulnerable --include-transitive` gate; `NuGetAudit` on | Mitigated (security.yml `sca` job, High/Critical fails build) |
| Container base-image supply-chain | MED | Digest-pin base images in the Dockerfile; Dependabot `docker` ecosystem; Trivy `fs`/`config` scan in CI | Mitigated (Dockerfile digest pins; Dependabot `docker`; security.yml `container` gate - pending first green CI run) |
| SSRF via avatar (future) | LOW | Backend does **not** fetch avatars (design). If ever added: https-only, host allowlist, block private IPs, no redirects | Mitigated (watch) |

## 6. Frontend (React) controls

| Concern | Sev | Control (prefer built-ins, no new deps) | Status |
|---------|-----|------------------------------------------|--------|
| XSS via `name`/`explanation` | HIGH | JSX text nodes only; **ban `dangerouslySetInnerHTML`** via `react/no-danger` lint; test a `<script>`-laden name renders inert | Mitigated (FE-1/9/15) |
| Avatar/link URL injection | HIGH | `safeUrl()` util (built-in `URL`): allow `https:` only, pin avatar host to `*.githubusercontent.com`; placeholder on fail; never build `href` from raw API fields | Mitigated (FE-3/11) |
| No Content-Security-Policy | MED | Strict prod CSP: `default-src 'self'; img-src 'self' https://*.githubusercontent.com; connect-src 'self' <api>; base-uri 'none'; object-src 'none'; frame-ancestors 'none'` | Mitigated (FE-13) |
| **CSP × rank theme (ADR-0011)** | MED | Deliver tier look via **stylesheet classes / CSS custom properties, NOT inline `style=`** - so CSP stays `style-src 'self'` without `unsafe-inline` | Mitigated (FE-8/13, `react/forbid-dom-props`) |
| Secret leak into Vite bundle | MED | Only non-secret `VITE_`-prefixed config; CI greps built bundle for `ghp_`/`github_pat_`; no prod source maps | Mitigated (FE-16) |
| Username path injection | MED | Client-side same regex + `encodeURIComponent()` when building the path | Mitigated (FE-4/7) |
| Unsafe error/response handling | MED | TanStack Query owns states; render backend messages as **text**; runtime shape-guard on the 200 body → friendly error, never a crash (FR-040) | Mitigated (FE-5/6) |
| npm supply-chain | MED | Lockfile + `npm ci` + `npm audit` gate; reject single-function deps per §7 | Mitigated (FE-1/16, security.yml) |
| Clickjacking (SharePage) | LOW | `frame-ancestors 'none'` (folded into CSP) | Mitigated (FE-13, `_headers`) |
| Visitor-IP leak to avatar CDN | LOW | `referrerpolicy="no-referrer"` + `loading="lazy"` on avatar `<img>` | Mitigated (FE-11) |

## 7. Dependency governance & minimalism

**Verdict from the audit: the stack is already near-minimal - zero packages need
replacing.** The backend runtime is almost entirely first-party BCL; every
third-party package is core infrastructure or test/build-only.

**The "single-function → write a util" rule** fires only when *all* hold:
- We use effectively one function / one narrow feature, **and**
- We could reimplement it correctly in **< ~50 lines** we'll own and test, **and**
- It is **not** security-sensitive (crypto, TLS, JSON/HTML parsing, auth) and not a correctness-critical state machine.

**Hard exclusion - never hand-roll core infrastructure:** React, `System.Text.Json`,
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
- §2) get no ID: nothing to build. **Status** reconciled against the shipped
code + tests in Pass 5.

| SEC | Control | Layer | Sev | Status |
|-----|---------|-------|-----|--------|
| SEC-001 | Username only as GraphQL `$login` variable; `.graphql` doc constant; STJ-escaped body (no interpolation) | infra | HIGH | Mitigated (SEC-T-2) |
| SEC-002 | PAT from user-secrets/env only; never in appsettings/logs/ProblemDetails/bundle; fail-fast if missing | infra+api | HIGH | Mitigated (SEC-002 fail-fast test, SEC-T-1) |
| SEC-003 | Per-IP `RateLimiter` + atomic global outbound-budget bucket; degrade to cache-or-503. The DR-005 reduced-query fallback reserves its **own** budget slot (in-client `TryAcquire` before the 2nd call), so the fallback cannot bypass the ceiling (ADR-0013) | api+infra | HIGH | Mitigated (SEC-T-4, RateLimitTests, loadtest C/D) |
| SEC-004 | `ForwardedHeaders` allowlist / `TrustedProxyHops` so real client IP resolves behind proxy/CDN | api | MED | Partial (impl. + spoof-ignored path tested; correct hop count is per-deploy - §11) |
| SEC-005 | Cache `SizeLimit` + per-entry `Size` + entry cap + 30-min TTL (memory-DoS) | infra | MED | Mitigated (SEC-005, SEC-T-8) |
| SEC-006 | STJ bounded `MaxDepth`; no polymorphic `$type`; handle GraphQL `errors[]` - branch on error **type** fail-closed: only a `data`-null, all-`RESOURCE_LIMITS_EXCEEDED` rejection triggers the reduced-query fallback (DR-005), which is **terminal** (never re-falls back); any mixed/other/unknown `errors[]` → Unavailable | infra | MED | Mitigated (SEC-T-6) |
| SEC-007 | `AddProblemDetails()`; dev exception page Development-only; generic 404/503/500, no leak | api | MED | Mitigated (SEC-007, QA-8) |
| SEC-008 | `UseHttpsRedirection()` + `UseHsts()` | api | MED | Mitigated (SEC-T-8) |
| SEC-009 | Explicit CORS origin allowlist, no `AllowCredentials()` | api | MED | Mitigated (SEC-T-8) |
| SEC-010 | Structured operational logs only; key on id/hash not login; never log headers/bodies/token | infra+api | MED | Mitigated (SEC-T-1) |
| SEC-011 | Typed `HttpClient` via factory; timeout; `MaxResponseContentBufferSize`; retry 5xx/429 only, honor `Retry-After`, never 404 | infra | MED | Mitigated (BE-7 client tests, SEC-T-13) |
| SEC-012 | FR-004 regex at edge, anchored + `Compiled` + `matchTimeout`, length-cap before match (ReDoS-safe); 400 pre-upstream | api+app | MED | Mitigated (SEC-T-3) |
| SEC-013 | Backend SCA gate (`dotnet list package --vulnerable` + `NuGetAudit`), High/Critical fails - *CI done* | ci | MED | Mitigated (security.yml `sca` job) |
| SEC-014 | Backend never fetches GitHub URLs (avatars); GraphQL endpoint constant - SSRF designed out | infra | LOW | Mitigated (by design; loadtest asserts endpoint never re-pointed) |
| SEC-015 | JSX text nodes only; ban `dangerouslySetInnerHTML` via `react/no-danger` | frontend | HIGH | Mitigated (FE-1/9/15) |
| SEC-016 | `safeUrl()` (built-in `URL`): https-only, avatar host pinned to `*.githubusercontent.com`, placeholder on fail | frontend | HIGH | Mitigated (FE-3/11) |
| SEC-017 | Strict prod CSP (`default-src 'self'`, pinned `img-src`, `frame-ancestors 'none'`, `base-uri 'none'`, `object-src 'none'`) | frontend | MED | Mitigated (FE-13) |
| SEC-018 | Rank/tier theme via CSS classes/custom properties, not inline `style=` (keeps CSP without `unsafe-inline`) | frontend | MED | Mitigated (FE-8/13) |
| SEC-019 | Only non-secret `VITE_` config bundled; no prod source maps; CI greps bundle for token patterns | frontend+ci | MED | Mitigated (FE-16) |
| SEC-020 | Client-side FR-004 regex + `encodeURIComponent()` when building the path | frontend | MED | Mitigated (FE-4/7) |
| SEC-021 | Runtime shape-guard on 200 body → friendly error, never crash; backend messages rendered as text | frontend | MED | Mitigated (FE-5/6) |
| SEC-022 | Frontend SCA gate (`npm ci` + `npm audit`), High/Critical fails - *CI done* | ci | MED | Mitigated (security.yml) |
| SEC-023 | Clickjacking: `frame-ancestors 'none'` on SharePage (folded into CSP) | frontend | LOW | Mitigated (FE-13, `_headers`) |
| SEC-024 | `referrerpolicy="no-referrer"` + `loading="lazy"` on avatar `<img>` | frontend | LOW | Mitigated (FE-11) |
| SEC-025 | Opt-out blocklist keyed on numeric id (not login); first gate on the resolved identity, authoritative even over a warm cache hit - rename can't evade (ADR-0012) | app | HIGH | Mitigated (SEC-T-9) |
| SEC-026 | OpenAPI/Swagger disabled/locked in Production | api | MED | Mitigated (SEC-T-7) |

## 8. Action items from Pass 1 (feed into requirements & tasks)
1. **[Doc reconciled]** Cache-key precision - the rendered sheet is looked up by **normalized login** (so warm requests skip GitHub); the determinism seed and blocklist bind to the **numeric id**. NFR-003 + ADR-0003 updated this pass.
2. **New frontend requirements to add:** ban `dangerouslySetInnerHTML` (lint-enforced); `safeUrl()` https-only avatar/link validation; strict prod CSP incl. `frame-ancestors 'none'`; rank theme via classes not inline `style`; `encodeURIComponent` + client-side regex; `referrerpolicy="no-referrer"` on avatar; runtime response-shape guard.
3. **New backend requirements to add:** username as GraphQL variable (explicit); STJ `MaxDepth` + response size cap; ProblemDetails + no dev exception page in prod; `ForwardedHeaders` allowlist; fail-fast on missing PAT; budget-guard thread-safety.
4. **Upgrade NFR-008/deps:** vuln scan from non-blocking → **build gate**; `npm ci`/locked restore.
5. **Confirm:** OpenAPI locked/disabled in production.

## 9. Residual risks to revisit next pass
- **Client-IP trust behind a CDN/WAF** - limiter + PII-safe logging both depend on resolving the real client IP; revisit when deploy topology is chosen.
- **Budget-guard concurrency & multi-node** - in-memory bucket is per-process; horizontal scaling multiplies real GitHub spend past NFR-008. Revisit at the Redis-swap point. **The DR-005 fallback adds a 2× amplification factor:** a hyper-active account admitted on a cache miss can cost two outbound calls (both budget-accounted), so size the eventual Redis ceiling for it. The fallback *rate* is logged (SEC-010) as the leading indicator of an A04 amplification attempt against known mega-accounts.
- **Profile enumeration / scraping** - even rate-limited, the endpoint is a public profile→character oracle; the opt-out blocklist is the only subject control. To keep the opt-out from *itself* becoming an oracle, a **Blocked** outcome returns the same generic 404 as a nonexistent user (BE-11) - the endpoint can't be used to confirm that a specific account exists and has opted out. (Organizations/bots get a distinct "personal profiles only" 404 - they have no privacy interest.)
- **GitHub as untrusted upstream** - model assumes GitHub returns well-formed data; revisit cert pinning if threat level rises.
- **Future avatar/image proxy** - the biggest latent SSRF/DoS surface; any backend fetch of a GitHub URL must re-open this model.
- **Markdown/rich-text rendering** - if a bio/README is ever rendered as HTML, re-open XSS; that is the one case that justifies DOMPurify, and only with CSP already in place.

## 10. Threat-model pass log
| Pass | Date | Scope | Notes |
|------|------|-------|-------|
| 1 | 2026-07-15 | OWASP Top 10 · React · .NET · dependency minimalism | Initial model. Found cache-key doc inconsistency (reconciled). Biggest real risks: GraphQL injection, token-budget DoS, GitHub-string XSS, npm supply-chain. |
| 2 | 2026-07-16 | Phase 5b API hardening (BE-14..17, SEC-T-1/4/5/7/8) | Implemented rate-limiting, transport/CORS, logging, OpenAPI. **Found & fixed an `X-Forwarded-For` footgun (SEC-004):** clearing both `KnownProxies` and `KnownIPNetworks` makes ASP.NET's ForwardedHeaders trust *all* proxies - now `X-Forwarded-*` is honoured only when a proxy allowlist is configured, else ignored. Pinned transitive `Microsoft.OpenApi` off 2.0.0 → 2.7.5 (GHSA-v5pm-xwqc-g5wc / NU1903), keeping the audit gate green. |
| 3 | 2026-07-16 | Phase 7 frontend build (FE-1..16) - all frontend controls SEC-015..024 | Implemented + tested every frontend control: `react/no-danger` + `react/forbid-dom-props` (no raw HTML, no inline style) fail the build; `safeUrl()` https+CDN pin; strict CSP via build-time `<meta>` + generated `_headers` (frame-ancestors is header-only); `encodeURIComponent` path + client regex; runtime shape guard; hardened avatar; bundle scan (no maps/tokens) + `npm audit` gate. §6 statuses → Mitigated. **New residual risks (§9):** (a) `frame-ancestors`/CSP header delivery depends on the host honouring `_headers` (Cloudflare Pages/Netlify format) - a different host must set the header at the platform; (b) the vendored `openapi.v1.json` is refreshed manually via `sync-contract.sh` (frontend CI is hermetic and can't reach the backend repo) - cross-repo contract drift is caught only when synced. No High/Critical deps (0 npm audit findings). |
| 4 | 2026-07-17 | Resource-limit fallback + "unmeasurable" state (ADR-0013; DR-005; FR-017/018/024) - architecture-council review (Clean-Arch / Security / Domain seats) | Hyper-active accounts (bagder/mitchellh) return HTTP 200 + `RESOURCE_LIMITS_EXCEEDED` with null data; the old mapper mis-served this **permanent** condition as a retryable 503. Added an in-adapter reduced-query fallback and an "unmeasurable"/"partial" ability state. **Council-required security changes landed:** the fallback's 2nd outbound call reserves its **own** budget slot (SEC-003 - closes the A04 amplification hole, verified by a budget-refusal test); `errors[]` handling now branches on error type **fail-closed** and the fallback is **terminal** (loop-safety test); the reduced query is a **separate constant embedded document** with `$login` still bound and server-computed `$from`/`$to` variables (SEC-001/014); size/depth caps unchanged and still apply to the smaller reduced body (SEC-011); the fallback emits one structured log keyed on the **login hash** only - never login/PAT/body/raw `errors[]` message (SEC-010). **New residual (§9):** 2× per-node outbound-spend amplification for mega-accounts; fallback rate is the alert signal. |
| 5 | 2026-07-19 | Pre-go-live reconciliation + deployment section | Reconciled every OWASP (§4), backend (§5), and register (§7a) status against the now-shipped, tested backend + frontend: promoted the implemented-and-tested controls (SEC-001/002/003/005/006/007/008/009/010/011/012/013/014/025/026 and all frontend SEC-015..024) from Partial/TODO → **Mitigated** with their citing `SEC-T-*`/`QA-*`/CI tests. **SEC-004 stays Partial** - it is implemented (Program.cs + ForwardedHeadersConfig, spoofed-header path covered by RateLimitTests) but its safety hinges on a **per-deploy** `TrustedProxyHops` value, so it is not "done" until set correctly at deploy (§11). Added **§11 Deployment & Runtime** (Cloud Run topology, secret injection, per-instance limit multiplication, `--max-instances=1`, ForwardedHeaders hops). **Container supply-chain (A06/A08) landed this same pass** - base images digest-pinned to their multi-arch index digests, a `docker` Dependabot ecosystem added, and a Trivy `fs`/`config` gate wired into `security.yml`; A06/A08 promoted to Mitigated (Trivy gate pending its first green CI run). |

---

## 11. Deployment & Runtime

The security posture above is only as strong as how the container is run. The
backend ships as a container (`./Dockerfile`) on **Cloud Run** (scale-to-zero,
free tier); the frontend is a static React build on **Cloudflare Pages** at
`camchalupa.dev`. The runbook and go-live checklist live in
[`DEPLOYMENT.md`](DEPLOYMENT.md); the security-load-bearing settings are below.

**Secret injection (SEC-002).** The GitHub PAT lives in **Google Secret
Manager** and is injected by Cloud Run at container start as the env var
`GitHub__Token`, which binds via `GitHubOptions` and **fail-fast-validates** at
startup (`Infrastructure/DependencyInjection.cs`, `ValidateOnStart`). It is
never in `appsettings`, never baked into the image (`Dockerfile` comment), and
never logged. **Rotation** = add a new secret version + redeploy (`--set-secrets
"GitHub__Token=github-pat:latest"`). The PAT must be **fine-grained,
"Public repositories, read-only," with an expiry** - it authenticates only the
service and never reaches the client (NFR-002).

**ForwardedHeaders / client-IP trust (SEC-004 - the deploy-time footgun).**
`ForwardedHeaders__TrustedProxyHops` must exactly match the real proxy depth:
**1** for direct Cloud Run, **2** if Cloudflare also proxies the API. This is a
security setting, not a convenience:
- **Too low** → the resolved client IP collapses to the edge IP, so per-IP rate
  limiting (SEC-003) partitions on one address and is effectively defeated, and
  PII-safe logging keys everyone the same.
- **Too high** → the middleware trusts a spoofable `X-Forwarded-For`, letting an
  attacker mint fresh per-IP buckets.
Left at its default `0`, `X-Forwarded-*` is ignored entirely (strict, safe, but
HTTPS-redirect/HSTS behind edge TLS relies on `X-Forwarded-Proto`, honoured only
when hops > 0). Set it deliberately per deploy; this is why SEC-004 is Partial.

**Per-instance limit multiplication (SEC-003).** The per-IP rate limiter and the
outbound GitHub budget guard (`GitHubBudget`) are **per-process, in-memory**, so
effective ceilings **multiply by the Cloud Run instance count**. Pin
**`--max-instances=1`** (or set `GitHubBudget:Limit = 5000 / maxInstances`) so
the ~4500/hr default budget stays under GitHub's 5000 pts/hr primary limit. The
`loadtest/` suite proves the budget guard caps outbound GitHub calls under a
distributed flood - but only for the modelled instance count. This is the
open **residual (§9)** for any future horizontal scaling.

**Transport (SEC-008).** Port 8080 is baked into the image
(`ASPNETCORE_HTTP_PORTS`). Production (the default environment) enables HSTS +
HTTPS redirect, which relies on `X-Forwarded-Proto` from the edge - honoured
only when `TrustedProxyHops > 0`, tying transport hardening back to the setting
above.

**CORS (SEC-009).** The allowlist is **empty by default** (`CorsOptions`), so no
browser origin is admitted until `Cors__AllowedOrigins__0` is set to the
frontend origin at deploy.

**Container supply-chain (A06/A08 - landed this pass).** Both base images in the
Dockerfile are now **digest-pinned** to their multi-arch manifest-list digests
(tag retained so Dependabot can still bump them), **Dependabot** tracks the
`docker` ecosystem alongside `nuget` + `github-actions`, and CI runs a **Trivy**
`fs` + `config` gate (High/Critical fails the build) in `security.yml`. The
runtime stays on the chiseled non-root `-noble-chiseled-extra` variant (no shell,
no package manager). The one caveat: the Trivy gate is newly added and has not
yet been observed green on a CI run - confirm on the first push.
