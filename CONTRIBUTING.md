# Contributing - Rolls & Repos

Rolls & Repos ships as **one product** across two repos, versioned in **lockstep**:
`rolls-and-repos-backend` (.NET API) and `rolls-and-repos-frontend` (React SPA). The
spec/system-of-record docs (`requirements.md`, `architecture.md`, `security.md`,
`tasks.md`, `docs/adr/`) live in the **backend** repo.

## Branching model (GitFlow)

```
main         ← historical reference; only ever receives merges FROM a deployed release
release/vX.Y ← the branch that is (or will be) LIVE; cut from develop when a feature set is ready
develop      ← integration branch; every task branch merges here
task/<desc>  ← one unit of work; branched FROM develop, deleted after it merges back
```

- **Never commit directly to `main`.** `main` is a historical record of what has been
  released; it only advances when a deployed `release/*` is merged back into it. It
  trails the live release branches - it is not itself the live branch.
- **`develop` is the base for all work.** Always branch from the latest `develop`.
- **Task branches:** `task/<short-description>` (e.g. `task/avatar-fallback`). Branch
  from `develop`; when the work is complete and green, merge back into `develop`
  (`--no-ff`) and **delete the task branch**.
- **Releases:** when a group of features is ready to go live, cut `release/vX.Y` from
  `develop`. That branch is what gets deployed; stabilise on it (fixes only, no new
  features). **After it is deployed, merge `release/vX.Y` into `main`** - and back into
  `develop` if it received fixes.

## Versioning (SemVer, FE + BE in lockstep)

The frontend (`package.json` `version`) and backend (`Directory.Build.props`
`<Version>`) **always carry the same number.** Current: **1.0.0**.

| Change | Bump | Example |
|---|---|---|
| A completed feature/task merged to `develop` | **PATCH** (3rd digit) | `1.0.0 → 1.0.1` |
| A release (feature set cut to `release/*` and deployed) | **MINOR** (2nd digit) | `1.0.7 → 1.1.0` |
| A deliberate breaking change / major milestone | **MAJOR** (1st digit) | `1.4.0 → 2.0.0` |

- Bump **both** repos together, even if only one changed - "the app is at vX.Y.Z".
- No release is planned for a while, so the version simply climbs the **patch** position
  (`1.0.x`) until the first release moves it to `1.1.0`.
- Surfaced at runtime: backend **`GET /version`** → `{"version":"1.0.z"}`; frontend a
  near-invisible corner marker (hover to reveal).

## Definition of done for a task
- Commits cite their requirement/task IDs (see `requirements.md` / `tasks.md`).
- Tests green:
  - backend - `dotnet test` (warnings-as-errors build; contract drift gate);
  - frontend - `npm run typecheck && npm run lint && npm test && npm run build`.
- **Both** repos' version PATCH-bumped in the same change.
- Merged into `develop` (`--no-ff`); the `task/*` branch deleted.
