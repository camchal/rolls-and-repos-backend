# ADR-0002: No end-user authentication (anonymous app)

**Status:** Accepted - 2026-07-15

## Context
Confusion arose over "who logs in." The app renders *public* GitHub data about a
subject who never interacts with it, for a visitor who just types a username.

## Decision
There is **no end-user authentication**: no accounts, sessions, passwords, or
OAuth for visitors or subjects. The only credential in the system is a single
**server-side service token** used to authenticate our backend to GitHub's API
(machine-to-machine, for rate limits). It never reaches any client.

## Consequences
- No auth surface to secure, no session store, no PII from visitors.
- Abuse control cannot rely on user identity → see ADR-0007 (rate limiting).
- The service token becomes the one sensitive secret → see ADR-0008.

## Alternatives rejected
- OAuth "log in with GitHub": unnecessary for public data, adds a large security
  surface and friction for zero benefit to the Core feature.
