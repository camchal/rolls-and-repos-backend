#!/usr/bin/env bash
# Regenerate the published OpenAPI contract (contract/openapi.v1.json) from the code.
# Run this after an intentional API change, then commit the refreshed file. CI fails if
# the committed contract drifts from the code (.github/workflows/contract.yml).
set -euo pipefail
cd "$(dirname "$0")/.."

UPDATE_CONTRACT=1 dotnet test tests/Api.Tests/Api.Tests.csproj \
  --filter "FullyQualifiedName~OpenApiContract" --nologo

echo "Contract refreshed: contract/openapi.v1.json"
