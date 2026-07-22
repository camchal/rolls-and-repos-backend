# ADR-0004: Result type for use-case outcomes

**Status:** Accepted - 2026-07-15

## Context
The handler can end in several non-exceptional ways: success, user-not-found,
subject-blocked, or upstream-unavailable. How it signals these shapes every
layer boundary and was the most under-specified decision in the plan.

## Decision
`GenerateCharacterSheetHandler` returns a **result type** - a discriminated
outcome (`Success | NotFound | Blocked | Unavailable`). The Api endpoint is the
**only** place that maps outcomes to HTTP status codes (200/404/404/503).

## Consequences
- Control-flow outcomes aren't modeled as exceptions.
- HTTP knowledge stays in the layer that owns HTTP; the handler stays transport-
  agnostic and easily unit-tested.
- Genuinely exceptional faults (bugs, misconfig) still throw and surface as 500.

## Alternatives rejected
- Typed exceptions for not-found/blocked: uses exceptions for ordinary flow.
- `OneOf`/`LanguageExt`: a functional dependency heavier than one purpose-built
  union needs to be.
