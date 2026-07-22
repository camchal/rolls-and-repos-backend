# ADR-0009: Enforce the dependency rule with architecture tests

**Status:** Accepted - 2026-07-15

## Context
The whole design rests on "Domain depends on nothing" and "Application depends
only on Domain." Project references block most violations, but a stray `using`
or transitive dependency can silently erode the boundary.

## Decision
Add an `Architecture.Tests` project using **NetArchTest** that asserts:
- Domain has no dependency on Application, Infrastructure, or Api.
- Application depends only on Domain.
- Infrastructure/Api do not leak inward.

## Consequences
- The dependency rule becomes executable and CI-enforced, not aspirational.
- A concrete, teachable artifact for the architecture class.
- Negligible maintenance - one small test file.

## Alternatives rejected
- Project references + review only: a transitive violation can slip through.
- Custom Roslyn analyzer / banned-symbol lists: heavier than needed.
