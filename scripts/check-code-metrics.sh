#!/usr/bin/env bash
set -euo pipefail

# Run from the application root after a locked restore. The caller supplies the built tool DLL.
tool=${1:?Pass the SharedKernel.CodeMetrics.Tool.dll path}
policy=.config/code-metrics
results=TestResults/code-metrics
mkdir -p "${results}"

git ls-files 'src/**/*.csproj' 'scripts/**/*.csproj' > "${results}/projects.txt"
dotnet "${tool}" scan "${results}/projects.txt" "${policy}/targets.json" "${policy}/baseline" "${results}/projects"
