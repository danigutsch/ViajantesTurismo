#!/usr/bin/env bash
set -euo pipefail

# Run from the application root after `dotnet tool restore`; the pinned code-metrics local tool does the scan.
policy=.config/code-metrics
results=TestResults/code-metrics
mkdir -p "${results}"

git ls-files 'src/**/*.csproj' 'scripts/**/*.csproj' > "${results}/projects.txt"
dotnet tool run code-metrics -- scan "${results}/projects.txt" "${policy}/targets.json" "${policy}/baseline" "${results}/projects"
