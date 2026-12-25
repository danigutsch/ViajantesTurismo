#!/usr/bin/env bash
# Runs in the build job of the shared CI workflow after the Release build, with full_validation of the selection in
# FULL_VALIDATION. The solution is restored; a selective run built only the affected projects.
set -euo pipefail
: "${FULL_VALIDATION:?}" "${RUNNER_TEMP:?}"

dotnet tool restore

# A high or critical NuGet advisory in the restore log of the job fails here unless an unexpired exception names it.
dotnet ci verify-restore-warnings --log TestResults/restore.log --report TestResults/restore-warnings.json \
  --exceptions .github/ci-warning-exceptions.json
dotnet release verify-lock-coverage

dotnet test --project tests/ViajantesTurismo.AppHost.Tests.Architecture/ViajantesTurismo.AppHost.Tests.Architecture.csproj \
  -c Release --no-build --no-restore -- --filter-class '*GovernedConstantTests' --explicit only

if [[ "${FULL_VALIDATION}" == false ]]; then
  inventory="${RUNNER_TEMP}/metrics-projects.txt"
  jq -r '.buildProjects[] | select(startswith("src/") or startswith("scripts/"))' TestResults/selection/selection.json > "${inventory}"
  if [[ ! -s "${inventory}" ]]; then
    echo "No affected production projects."
    exit 0
  fi
  bash scripts/check-code-metrics.sh "${inventory}"
else
  bash scripts/check-code-metrics.sh
fi
