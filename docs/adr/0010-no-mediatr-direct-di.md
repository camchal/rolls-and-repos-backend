# ADR-0010: No MediatR — inject the handler directly

**Status:** Accepted — 2026-07-15

## Context
Clean Architecture examples often route use cases through MediatR. This project
has exactly one use case (generate a character sheet).

## Decision
Inject `GenerateCharacterSheetHandler` directly into the minimal-API endpoint
via DI. Do not add MediatR or a custom dispatcher.

## Consequences
- The call graph stays explicit and easy to follow — better for learning.
- No pipeline-behavior indirection to reason about.
- If cross-cutting use-case concerns ever proliferate, revisit (new ADR).

## Alternatives rejected
- MediatR: indirection with no payoff at one handler; obscures the call graph.
