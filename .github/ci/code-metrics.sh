#!/usr/bin/env bash
# Runs in the metrics job of the shared CI workflow after a Release build without analyzers, with full_validation of the
# selection in FULL_VALIDATION. The solution is restored; a selective run built only the affected projects.
set -euo pipefail
: "${FULL_VALIDATION:?}" "${RUNNER_TEMP:?}"

dotnet tool restore

# The scan builds each project as the job did, without analyzers, so that nothing compiles twice.
export RunAnalyzers=false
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
