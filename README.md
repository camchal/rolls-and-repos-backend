# Rolls & Repos

Turn a **public GitHub profile** into a **D&D character sheet**. Enter a
username, get six ability scores, a class, and a character level — each derived
transparently from public developer activity.

This project is built **spec-driven**: the specification is the source of truth,
and code is a downstream artifact. We define behavior in full before we write
implementation.

## Spec-Driven Development flow (GitHub Spec Kit)

```
constitution  →  spec  →  plan  →  tasks  →  implement
   (done)       (draft)   (next)   (later)    (later)
```

1. **Constitution** — the non-negotiable project principles.
   → [`.specify/memory/constitution.md`](.specify/memory/constitution.md)
2. **Spec** — WHAT the product does and WHY. No technology. Numbered,
   testable requirements + the full stat-derivation logic.
   → [`specs/001-core-character-sheet/spec.md`](specs/001-core-character-sheet/spec.md)
3. **Plan** — HOW. Architecture, stack, data flow. *(not yet written)*
4. **Tasks** — ordered, testable work items derived from the plan. *(not yet)*
5. **Implement** — code that satisfies tasks; tests trace to requirements.

## Current status

| Artifact | State |
|----------|-------|
| Constitution v1.0.0 | ✅ ratified |
| Core Character Sheet spec | 📝 draft — 4 open questions to resolve |
| Plan | ⬜ not started |
| Tasks | ⬜ not started |

## Next step

Resolve the four open questions at the bottom of the
[spec](specs/001-core-character-sheet/spec.md#12-open-questions-rollup), then the
spec is ready for the planning phase.
