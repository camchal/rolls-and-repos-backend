# ADR-0007: Two-layer rate limiting

**Status:** Accepted — 2026-07-15

## Context
`GET /api/character/{username}` is public and unauthenticated (ADR-0002). Each
cache miss consumes shared GitHub token quota, so an abuser can drain the token
for everyone. Per-IP limiting alone is defeated by IP rotation.

## Decision
Layer two limits:
1. **Per-IP limit** (ASP.NET Core `RateLimiter`, per-IP window + global
   concurrency cap) — stops the casual single-source abuser.
2. **Global GitHub-budget guard** — an in-memory token-bucket over *outbound
   GitHub calls* per hour. When near the token budget, stop new upstream calls
   and serve cache-or-503.

The scarce resource (the token budget) is capped directly, so IP rotation cannot
push past the ceiling.

## Consequences
- Worst case is bounded and harmless: graceful 503 degradation, no data at risk.
- Both limiters are in-memory now; the cache/limiter ports allow a distributed
  (Redis) swap if we ever go multi-node.

## Alternatives rejected
- Per-IP only: defeated by rotation.
- CAPTCHA / proof-of-work / WAF now: premature; offload to a CDN/WAF only if real
  abuse appears (a config change, not code).
