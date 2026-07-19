# Deployment & Go-Live Runbook — Rolls & Repos (backend)

> **PREPARED — do NOT execute until ready to go live.**
> This is the pre-go-live runbook. Nothing here has been run in production. Work
> through the checklist top to bottom; the security-load-bearing settings are
> called out inline and cross-referenced to [`security.md`](security.md) §11.

## Topology

```
[ Browser ] ──► Cloudflare Pages (static React build)   camchalupa.dev
                     │  fetch(api origin)
                     ▼
              Cloud Run  ──►  container from ./Dockerfile  (scale-to-zero, free tier)
                     │            holds the PAT (Secret Manager), 30-min in-mem cache
                     ▼
              GitHub GraphQL API  (authenticated egress, one fine-grained PAT)
```

- **Backend:** a container built from [`./Dockerfile`](Dockerfile) on **Cloud
  Run** (scale-to-zero, perpetual free tier). Port **8080** is baked into the
  image (`ASPNETCORE_HTTP_PORTS`); Kestrel listens on `$PORT`.
- **Frontend:** a static React build on **Cloudflare Pages** (separate
  `rolls-and-repos-frontend` repo). Domain `camchalupa.dev` on Cloudflare.
- **Secret:** the GitHub PAT lives in **Google Secret Manager**, injected by
  Cloud Run at start as env var `GitHub__Token` (never in the image).

## Reference commands

These are the concrete command forms. Fill in project id / region / origin
before running. **Do not run until go-live.**

```bash
# 0. Point gcloud at the project (see checklist step 1).
gcloud config set project <PROJECT_ID>

# 1. Store the PAT in Secret Manager (checklist steps 2–3).
#    Create the secret from the PAT you minted, then read it back to confirm.
printf '%s' '<FINE_GRAINED_PAT>' | gcloud secrets create github-pat --data-file=-
# Rotation later = a NEW VERSION, then redeploy:
#   printf '%s' '<NEW_PAT>' | gcloud secrets versions add github-pat --data-file=-

# 2. Deploy from source, injecting the secret as GitHub__Token.
#    :latest resolves the newest secret version at each deploy (rotation-friendly).
gcloud run deploy rolls-and-repos-api \
  --source . \
  --region <REGION> \
  --allow-unauthenticated \
  --max-instances=1 \
  --set-secrets "GitHub__Token=github-pat:latest" \
  --set-env-vars "Cors__AllowedOrigins__0=https://camchalupa.dev,ForwardedHeaders__TrustedProxyHops=1"
```

Notes on the flags:

- `--set-secrets "GitHub__Token=github-pat:latest"` — the app binds this to
  `GitHubOptions` and **fails fast at startup if it is missing or blank**
  (`src/Infrastructure/DependencyInjection.cs`, `ValidateOnStart`). It is never
  read from `appsettings` and never logged (SEC-002).
- `--set-env-vars "Cors__AllowedOrigins__0=..."` — the CORS allowlist is
  **empty by default** (`src/Api/Configuration/CorsOptions.cs`); the API admits
  no browser origin until this points at the frontend origin (SEC-009).
- `ForwardedHeaders__TrustedProxyHops=1` — **1** for direct Cloud Run; use **2**
  if Cloudflare also proxies the API. See the warning below (SEC-004).
- `--max-instances=1` — **security-load-bearing.** See below (SEC-003).

## Security-load-bearing settings (read before deploying)

### ForwardedHeaders — `TrustedProxyHops` (SEC-004)
This decides how the real client IP is resolved behind the edge. Set it to the
**exact** number of trusted proxy hops:

- **1** — direct Cloud Run (the platform front end is the only hop).
- **2** — Cloudflare *also* proxies the API (edge → Cloudflare → Cloud Run).

Getting it wrong is a real vulnerability, not a nuisance:

- **Too low** → the resolved client IP collapses to the edge IP → per-IP rate
  limiting (SEC-003) buckets everyone together and is defeated; PII-safe logging
  keys every visitor the same.
- **Too high** → the middleware trusts a **spoofable** `X-Forwarded-For`, so an
  attacker can mint fresh per-IP buckets at will.

Left unset (`0`), `X-Forwarded-*` is ignored entirely — safe, but HTTPS redirect
+ HSTS behind edge TLS need `X-Forwarded-Proto`, honoured only when hops > 0.
Source: `src/Api/Configuration/ForwardedHeadersConfig.cs`, `src/Api/Program.cs`.

### `--max-instances=1` — per-instance limit multiplication (SEC-003)
The per-IP rate limiter and the outbound GitHub budget guard
(`src/Infrastructure/GitHub/GitHubBudget.cs`) are **per-process, in-memory**.
Effective ceilings **multiply by the running instance count**, so N instances
means N × the outbound GitHub spend. Pin `--max-instances=1` so the ~4500/hr
default budget stays under GitHub's 5000 pts/hr primary limit. If you must scale
past one instance, instead set `GitHubBudget:Limit = 5000 / maxInstances`. The
`loadtest/` suite (see [`loadtest/README.md`](loadtest/README.md)) proves the
budget guard caps outbound GitHub calls under a distributed flood for the
modelled instance count.

### CORS (SEC-009) and transport (SEC-008)
CORS admits nothing until `Cors__AllowedOrigins__0` is the frontend origin.
Production (the default environment) enables HSTS + HTTPS redirect, which relies
on `X-Forwarded-Proto` from the edge — so it only works once
`TrustedProxyHops > 0`.

## Go-live checklist (manual actions)

Tick each in order. Steps marked **[SEC]** change the security posture.

- [ ] **1. Create the GCP project** and set it as the active gcloud project
      (`gcloud config set project <PROJECT_ID>`). Enable the Cloud Run, Cloud
      Build, and Secret Manager APIs.
- [ ] **2. [SEC] Mint the PAT.** A **fine-grained** personal access token,
      scope **"Public repositories, read-only"**, with a **set expiry** (put a
      calendar reminder to rotate before it lapses). This is the one high-value
      secret (SEC-002).
- [ ] **3. [SEC] Store it in Secret Manager** as `github-pat`
      (`gcloud secrets create github-pat --data-file=-`). Never commit it, never
      put it in `appsettings`.
- [ ] **4. [SEC] Deploy with `--set-secrets "GitHub__Token=github-pat:latest"`**
      so Cloud Run injects the PAT at start. Confirm the container **started**
      (a missing/blank token fails fast at startup — a crash-loop here means the
      secret didn't bind).
- [ ] **5. [SEC] Set the CORS origin** — `Cors__AllowedOrigins__0` = the
      deployed frontend origin (`https://camchalupa.dev`). Verify a request from
      that origin gets an `Access-Control-Allow-Origin` grant and an unknown
      origin does not (SEC-009).
- [ ] **6. [SEC] Set `ForwardedHeaders__TrustedProxyHops`** — `1` for direct
      Cloud Run, `2` if Cloudflare fronts the API too. Verify per-IP 429s
      partition on the *real* client IP, not the edge IP (SEC-004).
- [ ] **7. [SEC] Pin `--max-instances=1`** (or set
      `GitHubBudget:Limit = 5000 / maxInstances`) so the outbound budget stays
      under GitHub's 5000 pts/hr (SEC-003).
- [ ] **8. (Optional) Custom `api.` domain** — map an `api.camchalupa.dev` (or
      similar) hostname to the Cloud Run service via a domain mapping / Cloudflare
      DNS. If Cloudflare proxies it, bump `TrustedProxyHops` to `2` (step 6).
- [ ] **9. Wire the frontend** — point the frontend's API base URL at the Cloud
      Run (or custom `api.`) origin; confirm CSP `connect-src` on the frontend
      allows it.
- [ ] **10. Set up a log-based alert** on **503 / 429 spikes** (Cloud
      Monitoring log-based metric on the response status → alerting policy). A
      surge of 503s means the budget guard is shedding load (possible abuse or a
      GitHub outage); a surge of 429s means per-IP limiting is firing. Also alert
      on the reduced-query **fallback rate** (the A04 mega-account amplification
      signal — security.md §9).
- [ ] **11. Smoke test** — `GET /health` returns `{"status":"ok"}`; `GET /version`
      returns the deployed version; `GET /api/character/<a-real-user>` returns a
      sheet; OpenAPI is **404 in Production** (SEC-026).
- [ ] **12. Confirm secret hygiene** — the PAT does not appear in Cloud Run logs
      or the response bodies, and CI's secret + SCA gates
      (`.github/workflows/security.yml`) are green on the deployed commit.

## Rotation & rollback

- **Rotate the PAT:** add a new Secret Manager version
  (`gcloud secrets versions add github-pat --data-file=-`) and **redeploy**
  (`:latest` picks up the new version). Then disable the old version.
- **Rollback:** Cloud Run keeps revisions — route 100% traffic back to the prior
  healthy revision from the console or `gcloud run services update-traffic`.
