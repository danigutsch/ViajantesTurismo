#!/usr/bin/env bash
# Runs in each test job of the shared CI workflow before the slice, with the slice name in SLICE and the pinned
# candidate staged.
set -euo pipefail
: "${SLICE:?}" "${GITHUB_ENV:?}" "${GITHUB_WORKSPACE:?}" "${RUNNER_TEMP:?}"

dotnet tool restore

# `dotnet dev-certs https --trust` can exit with code 4 on Linux runners although the certificate is trusted for the user.
dotnet dev-certs https --trust || true
echo "SSL_CERT_DIR=${HOME}/.aspnet/dev-certs/trust" >> "${GITHUB_ENV}"

if [[ "${SLICE}" == hosted-tests ]]; then
  # The pinned WCAG browser engine of the accessibility tests.
  archive="${RUNNER_TEMP}/accessibility-checker-engine-4.0.35.tgz"
  bundle="${RUNNER_TEMP}/vt-equal-access-4.0.35.js"
  source="https://registry.npmjs.org/accessibility-checker-engine/-/accessibility-checker-engine-4.0.35.tgz"
  curl --fail --silent --show-error --location --proto '=https' --max-time 60 --retry 3 \
    --output "${archive}" "${source}"
  printf '%s  %s\n' 'e0d00253f68180a1064fa36467012fe8ed1682fffa0b2072b66a9cacaaff702e' "${archive}" \
    | sha256sum --check --strict
  tar -xOzf "${archive}" package/ace.js > "${bundle}"
  echo "VT_WCAG_ENGINE_PATH=${bundle}" >> "${GITHUB_ENV}"

  # The job retains the evidence directory of the slice, so the attempt diagnostics of a failed run are kept with it.
  echo "VT_TEST_ATTEMPT_DIAGNOSTICS_DIR=${GITHUB_WORKSPACE}/TestResults/selection/execution-${SLICE}/test-attempts" >> "${GITHUB_ENV}"
fi
