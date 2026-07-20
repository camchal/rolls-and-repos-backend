# Rolls & Repos

Turn a **public GitHub profile** into a **D&D character sheet**. Enter a
username, get six ability scores, a class, and a character level - each derived
transparently from public developer activity.

This project is built **spec-driven**: the specification is the source of truth,
and code is a downstream artifact. We define behavior in full before we write
implementation.

## Spec-Driven Development flow (GitHub Spec Kit)

```
constitution  →  spec  →  plan  →  tasks  →  implement
   (done)       (done)   (done)   (done)     (done)
```

1. **Constitution** - the non-negotiable project principles.
   → [`.specify/memory/constitution.md`](.specify/memory/constitution.md)
2. **Spec** - WHAT the product does and WHY. No technology. Numbered,
   testable requirements + the full stat-derivation logic.
   → [`specs/001-core-character-sheet/spec.md`](specs/001-core-character-sheet/spec.md)
3. **Plan** - HOW. Architecture, stack, data flow.
   → [`plan.md`](plan.md) · [`architecture.md`](architecture.md)
4. **Tasks** - ordered, testable work items derived from the plan; every task
   cites its FR/NFR/DR/ADR/SEC IDs. → [`tasks.md`](tasks.md)
5. **Implement** - code that satisfies tasks; tests trace to requirements.

## Current status

**Implementation complete; pre-go-live hardening in progress.** The .NET 10
Clean-Architecture backend (all phases) and the separate React+TS frontend are
built, tested, containerized for Cloud Run, and load-tested. We have **not gone
live yet**.

| Artifact | State |
|----------|-------|
| Constitution v1.0.0 | ✅ ratified |
| Core Character Sheet spec + requirements | ✅ drafted; `Cmax` calibrated (`v2-firehose`, n=490) |
| Plan + architecture | ✅ drafted |
| Tasks (phased, ID-traceable) | ✅ written |
| Backend (.NET 10 Clean Architecture) | ✅ implemented + tested |
| Frontend (React+TS, separate repo) | ✅ implemented + tested |
| Containerization (Cloud Run) + load test | ✅ done |
| Threat model (`security.md`) | ✅ Pass 5 - controls reconciled to shipped code |
| Go-live | ⬜ pre-go-live hardening in progress |

## Next step

Pre-go-live hardening and deploy. See [`DEPLOYMENT.md`](DEPLOYMENT.md) for the
runbook + checklist and [`security.md`](security.md) §11 for the
security-load-bearing runtime settings. The container supply-chain gates
(digest-pinned base images + Trivy + `docker` Dependabot) landed in this security
pass, and the `Cmax` ceilings are now empirically calibrated (`v2-firehose`, n=490 -
see [`scripts/calibrate`](scripts/calibrate/README.md)).
