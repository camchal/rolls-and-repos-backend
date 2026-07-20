# ADR-0006: Time-free Domain

**Status:** Accepted - 2026-07-15

## Context
Account age (CON, Level) and the "last 12 months" window depend on the current
time. Reading the wall clock inside derivation would break byte-for-byte
determinism (NFR-005) and cause golden fixtures to rot as time passes.

## Decision
Infrastructure pre-computes all time-derived quantities (e.g. `ageInDays`, the
windowed contribution totals) into the immutable `ProfileSnapshot`. The Domain
receives only integers and never references a clock or `DateTime`.

## Consequences
- The Domain is a pure function of integers → reproducible, fixtures never rot.
- "Now" is captured once, at fetch time, in Infrastructure.
- No `IClock` abstraction in the Domain - the point is the Domain doesn't know
  time exists.

## Alternatives rejected
- Compute age in the Domain from a `CapturedAt`: still deterministic, but leaks
  date-awareness into the pure core.
- Read `DateTime.UtcNow` in the calculator: non-deterministic; rejected.
