# ADR-0001: Clean Architecture with four layers

**Status:** Accepted — 2026-07-15

## Context
The interesting, valuable part of the system is the derivation logic, which the
constitution requires to be deterministic and unit-testable in isolation. The
system also depends on volatile externals (GitHub's API, a cache).

## Decision
Use Clean Architecture with four backend projects — Domain, Application,
Infrastructure, Api — and the Dependency Rule: source dependencies point only
inward. Application defines ports (interfaces); Infrastructure implements them.

## Consequences
- The Domain compiles with zero third-party references → determinism and
  fixture testing come for free.
- External systems are swappable details behind ports.
- Slightly more project ceremony than a single-project app — accepted as the
  teachable, maintainable trade for a class on architecture.

## Alternatives rejected
- Single-project / layered-folders-only: too easy to leak framework concerns
  into the core.
