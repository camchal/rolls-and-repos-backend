# Rolls & Repos

Turns a public GitHub profile into a D&D character sheet: six ability scores, a
class, and a level, derived deterministically from public GitHub activity.

Backend derivation engine and system of record. The React frontend that renders
the sheet lives in [rolls-and-repos-frontend](../rolls-and-repos-frontend).

## Tech stack

.NET 10, C#, Clean Architecture (Domain / Application / Infrastructure / Api),
GitHub GraphQL API, xUnit + NetArchTest, Docker, Google Cloud Run.

## Endpoints

| Method | Route | Returns |
|--------|-------|---------|
| GET | `/api/character/{username}` | Character sheet JSON (`CharacterSheetDto`) |
| GET | `/health` | Liveness probe |
| GET | `/version` | Build and calibration version info |

## Application flow

```mermaid
flowchart LR
    Client -->|GET /api/character/username| Api
    Api --> Cache{cached?}
    Cache -->|hit| Api
    Cache -->|miss| GitHub[GitHub GraphQL]
    GitHub --> Domain[Derivation]
    Domain --> Cache
    Api -->|character sheet JSON| Client
```

## Layers

```mermaid
flowchart LR
    Api --> Application
    Infrastructure --> Application
    Application --> Domain
```

Same profile always produces the same character; randomness is seeded from the
account id, never the clock. Design docs, ADRs, and the threat model live in the
repo (`specs/`, `docs/adr/`, `security.md`).

## Run locally

```bash
dotnet test                     # full suite
dotnet run --project src/Api    # needs GitHub:Token via user-secrets or env
```

## License

_TODO: add a LICENSE before making this repo public._
