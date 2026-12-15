#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
dotnet restore PetaPoco.sln --locked-mode
dotnet build PetaPoco.Tests.Integration --no-restore -c Release
dotnet restore validation/Benchmarks --locked-mode
dotnet restore validation/Projection --locked-mode
dotnet test PetaPoco.Tests.Unit --no-restore -c Release --logger trx --results-directory artifacts
dotnet pack PetaPoco --no-restore -c Release -o artifacts
dotnet build validation/Benchmarks --no-restore -c Release
dotnet build validation/Projection --no-restore -c Release

# Never reuse a previously installed copy of the same development version.
cache=$(mktemp -d "$PWD/artifacts/consumer-XXXXXXXX")
dotnet restore validation/Upstream --locked-mode --packages "$cache"
dotnet restore validation/Consumer --packages "$cache"
if [[ -n "${PETAPOCO_TEST:-}" ]]; then
  dotnet run --project validation/Consumer --no-restore -c Release
  dotnet run --project validation/Upstream --no-restore -c Release
  dotnet run --project validation/Projection --no-build -c Release
else
  dotnet run --project validation/Consumer --no-restore -c Release -- --check-package
fi

dotnet restore validation/Conflict --packages "$cache" --configfile validation/Consumer/NuGet.Config
if dotnet build validation/Conflict --no-restore -c Release >artifacts/conflict.log 2>&1; then
  echo "Expected mixed-package build to fail" >&2
  exit 1
fi
grep -q 'error BBFH001' artifacts/conflict.log || { cat artifacts/conflict.log; exit 1; }

# Both package consumers must load the exact net10.0 assembly just packed.
dotnet restore validation/Comparison/Reference --locked-mode
dotnet restore validation/Comparison/Fork --packages "$cache"
for project in validation/Comparison/{Reference,Fork}; do
  dotnet build "$project" --no-restore -c Release
done
for project in validation/Consumer validation/Comparison/Fork; do
  cmp PetaPoco/bin/Release/net10.0/PetaPoco.dll "$project/bin/Release/net10.0/PetaPoco.dll"
done
