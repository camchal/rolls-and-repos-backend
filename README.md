# Rolls & Repos

Turns a public GitHub profile into a D&D character sheet: six ability scores, a
class, and a level, derived deterministically from public GitHub activity.

Backend derivation engine and system of record. The React frontend that renders
the sheet lives in [rolls-and-repos-frontend](https://github.com/camchal/rolls-and-repos-frontend).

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

### 1. Install the .NET 10 SDK

**macOS**
```bash
brew install dotnet
```

**Windows**
```powershell
winget install Microsoft.DotNet.SDK.10
```

Verify with `dotnet --version` (expect `10.x`).

### 2. Create a GitHub token

The backend reads public profile data via the GitHub GraphQL API, so it needs a
personal access token. Create a fine-grained token at
**GitHub → Settings → Developer settings → Personal access tokens → Fine-grained tokens**
with **Repository access: Public repositories (read-only)**.

<p align="center">
  <img src="docs/media/github-pat.png" alt="Creating a fine-grained GitHub personal access token" width="720">
</p>

### 3. Store the token in user-secrets

Run once per machine (same command on macOS and Windows):

```bash
dotnet user-secrets set "GitHub:Token" "github_pat_your_token_here" --project src/Api
```

The token stays outside the repo (never committed). CI and prod use the
`GitHub__Token` environment variable instead.

### 4. Run

```bash
dotnet test                     # full suite
dotnet run --project src/Api    # serves http://localhost:5231
```

Check it: `curl http://localhost:5231/api/character/octocat`.

## License

_TODO: add a LICENSE before making this repo public._
