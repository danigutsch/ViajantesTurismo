#!/usr/bin/env bash
set -euo pipefail

# Run from the application root after `dotnet tool restore`; the pinned code-metrics local tool does the scan.
# An optional argument names a file that lists the projects to scan, one per line; the default is every production project.
policy=.config/code-metrics
results=TestResults/code-metrics
mkdir -p "${results}"

if [[ $# -gt 0 ]]; then
  cp "$1" "${results}/projects.txt"
else
  git ls-files 'src/**/*.csproj' 'scripts/**/*.csproj' > "${results}/projects.txt"
fi
dotnet tool run code-metrics -- scan "${results}/projects.txt" "${policy}/targets.json" "${policy}/baseline" "${results}/projects"
