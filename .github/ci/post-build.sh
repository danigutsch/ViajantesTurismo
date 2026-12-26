#!/usr/bin/env bash
# Runs in the build job of the shared CI workflow after the Release build, with full_validation of the selection in
# FULL_VALIDATION. The solution is restored; a selective run built only the affected projects.
set -euo pipefail
: "${FULL_VALIDATION:?}"

dotnet tool restore

# A high or critical NuGet advisory in the restore log of the job fails here unless an unexpired exception names it.
dotnet ci verify-restore-warnings --log TestResults/restore.log --report TestResults/restore-warnings.json \
  --exceptions .github/ci-warning-exceptions.json
dotnet release verify-lock-coverage

# The constant check reads the compiler inputs of every production project, and a selective run built only the
# affected ones, so the rest of the solution is built here.
if [[ "${FULL_VALIDATION}" == false ]]; then
  dotnet build ViajantesTurismo.slnx -c Release --no-restore
fi

dotnet test --project tests/ViajantesTurismo.AppHost.Tests.Architecture/ViajantesTurismo.AppHost.Tests.Architecture.csproj \
  -c Release --no-build --no-restore -- --filter-class '*GovernedConstantTests' --explicit only
