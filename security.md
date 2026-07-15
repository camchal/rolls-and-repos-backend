# Security & Threat Model — Rolls & Repos

**Status:** Living document · **Pass:** 1 · **Date:** 2026-07-15 · **Constitution:** v1.0.0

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
| XSS via `name`/`explanation` | HIGH | JSX text nodes only; **ban `dangerouslySetInnerHTML`** via `react/no-danger` lint; test a `<script>`-laden name renders inert | Partial |
| Avatar/link URL injection | HIGH | `safeUrl()` util (built-in `URL`): allow `https:` only, pin avatar host to `*.githubusercontent.com`; placeholder on fail; never build `href` from raw API fields | TODO |
| No Content-Security-Policy | MED | Strict prod CSP: `default-src 'self'; img-src 'self' https://*.githubusercontent.com; connect-src 'self' <api>; base-uri 'none'; object-src 'none'; frame-ancestors 'none'` | TODO |
| **CSP × rank theme (ADR-0011)** | MED | Deliver tier look via **stylesheet classes / CSS custom properties, NOT inline `style=`** — so CSP stays `style-src 'self'` without `unsafe-inline` | TODO |
| Secret leak into Vite bundle | MED | Only non-secret `VITE_`-prefixed config; CI greps built bundle for `ghp_`/`github_pat_`; no prod source maps | Partial |
| Username path injection | MED | Client-side same regex + `encodeURIComponent()` when building the path | TODO |
| Unsafe error/response handling | MED | TanStack Query owns states; render backend messages as **text**; runtime shape-guard on the 200 body → friendly error, never a crash (FR-040) | Partial |
| npm supply-chain | MED | Lockfile + `npm ci` + `npm audit` gate; reject single-function deps per §7 | TODO |
| Clickjacking (SharePage) | LOW | `frame-ancestors 'none'` (folded into CSP) | TODO |
| Visitor-IP leak to avatar CDN | LOW | `referrerpolicy="no-referrer"` + `loading="lazy"` on avatar `<img>` | TODO |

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

## 8. Action items from Pass 1 (feed into requirements & tasks)
1. **[Doc reconciled]** Cache-key precision — the rendered sheet is looked up by **normalized login** (so warm requests skip GitHub); the determinism seed and blocklist bind to the **numeric id**. NFR-003 + ADR-0003 updated this pass.
2. **New frontend requirements to add:** ban `dangerouslySetInnerHTML` (lint-enforced); `safeUrl()` https-only avatar/link validation; strict prod CSP incl. `frame-ancestors 'none'`; rank theme via classes not inline `style`; `encodeURIComponent` + client-side regex; `referrerpolicy="no-referrer"` on avatar; runtime response-shape guard.
3. **New backend requirements to add:** username as GraphQL variable (explicit); STJ `MaxDepth` + response size cap; ProblemDetails + no dev exception page in prod; `ForwardedHeaders` allowlist; fail-fast on missing PAT; budget-guard thread-safety.
4. **Upgrade NFR-008/deps:** vuln scan from non-blocking → **build gate**; `npm ci`/locked restore.
5. **Confirm:** OpenAPI locked/disabled in production.

## 9. Residual risks to revisit next pass
- **Client-IP trust behind a CDN/WAF** — limiter + PII-safe logging both depend on resolving the real client IP; revisit when deploy topology is chosen.
- **Budget-guard concurrency & multi-node** — in-memory bucket is per-process; horizontal scaling multiplies real GitHub spend past NFR-008. Revisit at the Redis-swap point.
- **Profile enumeration / scraping** — even rate-limited, the endpoint is a public profile→character oracle; the opt-out blocklist is the only subject control.
- **GitHub as untrusted upstream** — model assumes GitHub returns well-formed data; revisit cert pinning if threat level rises.
- **Future avatar/image proxy** — the biggest latent SSRF/DoS surface; any backend fetch of a GitHub URL must re-open this model.
- **Markdown/rich-text rendering** — if a bio/README is ever rendered as HTML, re-open XSS; that is the one case that justifies DOMPurify, and only with CSP already in place.

## 10. Threat-model pass log
| Pass | Date | Scope | Notes |
|------|------|-------|-------|
| 1 | 2026-07-15 | OWASP Top 10 · React · .NET · dependency minimalism | Initial model. Found cache-key doc inconsistency (reconciled). Biggest real risks: GraphQL injection, token-budget DoS, GitHub-string XSS, npm supply-chain. |
