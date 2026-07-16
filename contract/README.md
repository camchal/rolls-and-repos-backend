# API contract

`openapi.v1.json` is the **published FE↔BE contract** — the OpenAPI 3.1 document for
`GET /api/character/{username}`, generated from the backend code (BE-17). It is the
single source of truth for the request/response shapes; the frontend generates its
`types.ts` from this file (FE-2), so neither side hand-writes the types.

## How it's produced
The document is emitted by the backend's built-in OpenAPI generation and captured to
this file by the `OpenApiContractTests` drift test. The request-derived `servers`
block is stripped (the frontend sets its own base URL).

## Keeping it in sync
- **Verify (default):** `dotnet test` fails if the code and this file have drifted.
- **Refresh after an intentional API change:** `./scripts/update-contract.sh`
  (i.e. `UPDATE_CONTRACT=1 dotnet test --filter OpenApiContract`), then commit the diff.
- **CI:** `.github/workflows/contract.yml` regenerates the file and fails the build on
  any uncommitted drift.

## Frontend consumption (FE-2, in `rolls-and-repos-frontend`)
Generate types from this contract, e.g.:

```
npx openapi-typescript openapi.v1.json -o src/api/types.ts
```

FE-2 wires that into the frontend build with its own drift gate.
