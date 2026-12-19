# Development Setup

Canonical local setup guide and tooling inventory for contributors. The root [README](../README.md) holds only the
quick start; [CONTRIBUTING](../CONTRIBUTING.md) holds the workflow, build, test, and pull request rules.

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) - Exact version specified in `global.json`
- Container runtime (for PostgreSQL):
    - [Podman](https://podman.io/) (recommended, open source) or
    - [Docker Desktop](https://www.docker.com/products/docker-desktop)
- IDE:
    - [Visual Studio Code](https://code.visualstudio.com/) (recommended, open source) or
    - [Visual Studio 2026](https://visualstudio.microsoft.com/) version 18.12 or later (Microsoft supports
        targeting `net11.0` only from 18.12; see
        [.NET SDK, MSBuild, and Visual Studio versioning](https://learn.microsoft.com/dotnet/core/porting/versioning-sdk-msbuild-vs)) or
    - [JetBrains Rider](https://www.jetbrains.com/rider/)

**Note for VS Code users:** Open the workspace using `ViajantesTurismo.code-workspace`
for the best development experience.

## Quick Setup

The setup scripts stage the pinned SharedKernel candidate before they restore dependencies; the
[application consumption guide](sharedkernel/development.md#stage-the-candidate) describes the
`--library-root` and `--feed` options. Library sources, samples, and benchmarks live in the
[standalone library repository](https://github.com/danigutsch/PandaBear.SharedKernel).

Run the automated setup script to verify required dependencies and point you to optional tools:

```powershell
# Windows (PowerShell)
.\setup-dev.ps1
.\setup-dev.ps1 -InstallSdk # Install the exact SDK when it is missing

# Unix/Linux/macOS (Bash)
bash setup-dev.sh
bash setup-dev.sh --install-sdk # Install the exact SDK when it is missing
```

This script will:

- Verify the exact .NET SDK version pinned in `global.json`
- Install a missing exact SDK side-by-side only when explicitly requested
- Build the CI tool from the pinned SharedKernel source and stage the pinned candidate
- Restore .NET dependencies (`dotnet restore --locked-mode`)
- Restore .NET local tools (`dotnet tool restore` - includes dotnet-ef, reportgenerator, Aspire CLI, and the
  SharedKernel tools `dotnet ci`, `dotnet repo`, `dotnet release`, `dotnet docs`,
  `dotnet browsermcp`, `dotnet codefix`, and `dotnet loadtest`)
- Verify PowerShell availability for Playwright browser installation
- Explain the Playwright browser install step (`dotnet ci install-playwright` after build)
- Detect optional PSScriptAnalyzer for PowerShell linting (both scripts check for it; the Bash script needs `pwsh`)
- Detect optional `k6` availability for `tests/performance/`
- Explain CI-owned linting and optional local commit validation

## Tooling inventory

This section is the canonical inventory of required local tools, optional local tools, CI-only tools, and
devcontainer-provided tools. [CONTRIBUTING](../CONTRIBUTING.md) and `AGENTS.md` point here.

Required local tools for normal development:

- `.NET 11 SDK` matching `global.json`
- container runtime for Aspire-managed dependencies

Optional local tools by task:

- `pwsh` (PowerShell 7): required for `setup-dev.ps1 -InstallSdk`, `scripts/*.ps1` and Playwright browser installation on Linux/macOS
- `PSScriptAnalyzer`: optional local PowerShell linting
- `k6`: optional performance/load testing under `tests/performance/`
- `shellcheck`: optional unless you want to lint the setup scripts locally
- `gitleaks`: optional standalone local secret scanning

CI-only tools by default:

- the markdownlint action and shellcheck of the CI Lint job
- dependency-review, secret-scanning, and workflow-governance tooling owned by GitHub Actions

Devcontainer-provided tools:

- the repo-pinned .NET SDK and restored local .NET tools inside the container
- Git and Docker access inside the documented VS Code Dev Container workflow
- repository-specific VS Code extensions and settings from `.devcontainer/**`

## Local worktree convention

- Put repository-local Git worktrees under `.worktrees/`
- Agents should always use repository-local Git worktrees for issue work
- `.worktrees/` is ignored and intended only for local workspace management, not committed project structure
- Keep every exact SDK pinned by `main` or an active worktree installed side-by-side in `~/.dotnet`
- Remove an SDK only after `main` and every active worktree have stopped pinning that version

Each worktree resolves its own `global.json`. The setup scripts inspect the installed SDK inventory even
when `dotnet --version` cannot resolve the pinned version. They never remove another SDK. Installation is
opt-in, downloads the exact archive from Microsoft's release metadata, verifies its SHA-512 hash, and then
adds only files that are not already present in the shared SDK root. The Unix bootstrap requires `jq` to parse SDK metadata; it does not invoke Python.

The supported local helper-tool model is intentionally npm-minimized. Prefer repo-pinned
`.NET` tools, the stage-0 setup scripts, and digest-pinned lint containers over transient package
execution. See [local-tool-security.md](local-tool-security.md).

Documentation link checks use `dotnet repo verify-links`, which scans the files
that the `links` section of `.config/sharedkernel-repo.json` selects. The check validates local Markdown and
selected text links and anchors, blocks GitHub issue and pull request references by URL, path, or bare
numeric shorthand in maintained docs, and avoids external URL probing in PR gating to keep lint stable.
`dotnet repo verify-references` applies the same issue and pull request reference rule to every tracked text
file that the `references` section selects; each exclusion there states why its files may hold references.

## Manual Setup (Alternative)

If you prefer manual setup or the automated script doesn't work:

```bash
# 1. Clone and navigate to repository
git clone https://github.com/danigutsch/ViajantesTurismo.git
cd ViajantesTurismo

# 2. Verify or explicitly install the exact SDK pinned in global.json
bash scripts/bootstrap-dotnet.sh --install-dir "$HOME/.dotnet"
bash scripts/bootstrap-dotnet.sh --install --install-dir "$HOME/.dotnet"

# 3. Stage the pinned SharedKernel candidate (manual steps: docs/sharedkernel/development.md#stage-the-candidate),
#    then restore .NET dependencies and tools
dotnet restore --locked-mode
dotnet tool restore

# 4. Build once so the generated Playwright installer exists
dotnet build ViajantesTurismo.slnx --no-restore

# 5. Install Playwright browsers (requires pwsh on Linux/macOS; add --with-dependencies on supported Ubuntu)
dotnet ci install-playwright --project tests/ViajantesTurismo.AppHost.Tests/ViajantesTurismo.AppHost.Tests.csproj --browser chromium

# 6. Install PowerShell linting (optional, when working on PowerShell scripts)
Install-Module -Name PSScriptAnalyzer -Scope CurrentUser

# 7. Optional performance testing tool
# macOS: brew install k6
# Windows: winget install k6 --source winget
# Linux: follow the official install guide

# 8. Optional local commit validation
printf "%s\n" "feat: example message" > /tmp/commit-msg.txt
dotnet ci verify-commit-message --file /tmp/commit-msg.txt
```

On Linux, `pwsh` is required for the generated Playwright installer, and Aspire HTTPS
trust may also require `SSL_CERT_DIR` to include `$HOME/.aspnet/dev-certs/trust`.
The setup scripts check both conditions.

Playwright installs browser system dependencies only with `--with-dependencies` on the Ubuntu versions it
supports; Playwright 1.65.2 (the version pinned in `Directory.Packages.props`) supports Ubuntu 26.04. On other Linux
distributions (for example Ubuntu 25.10), browser download alone is not enough. Install the runtime libraries
manually before running system tests:

```bash
sudo apt-get update
sudo apt-get install -y libnspr4 libnss3 libasound2t64
```

See `setup-dev.ps1` or `setup-dev.sh` for detailed steps.

## Optional: Performance and Load Testing

Performance scenarios live under `tests/performance/` and run with `k6`, an optional external CLI rather than a
repo-pinned package dependency.
Do not vendor or download a repo-local `k6` binary; install it at user/system level from a trusted package
manager, or use the explicit Docker mode for a digest-pinned local run.

Install `k6` only if you plan to run those scenarios:

- macOS: `brew install k6`
- Windows: `winget install k6 --source winget`
- Linux: follow the official install guide: <https://grafana.com/docs/k6/latest/set-up/install-k6/>

Example run:

```bash
dotnet loadtest run --scenario file-upload-scan
```

`dotnet loadtest` runs the scenarios that `.config/sharedkernel-k6.json` configures; for
`file-upload-scan` it starts its own benchmark-only Kestrel host on an ephemeral loopback port.
Docker k6 runs only with `--container` and a digest-pinned image.

The Admin smoke scenario runs as an opt-in AppHost resource, a pinned k6 container that starts on
request from the Aspire dashboard or CLI and signs in with a read-only service account:

```bash
VT_ASPIRE_ENABLE_PERFORMANCE_TESTS=1 dotnet tool run aspire run
```

See `tests/performance/README.md`, `tests/performance/k6/README.md`, and
[file-and-stream-benchmark-baselines.md](file-and-stream-benchmark-baselines.md) for profiles, thresholds, tool behavior, security
defaults, and output details.

## Optional: Dev Containers

If you prefer a containerized development environment, the repository includes a
VS Code Dev Container configuration. `.devcontainer/on-create.sh` runs `setup-dev.sh`, which stages
the pinned SharedKernel candidate inside the container; it needs no library checkout or feed mount.
For prerequisites, lifecycle behavior, the shared local smoke command, and the minimum validation
checklist, see [DEVCONTAINERS.md](DEVCONTAINERS.md).

## Running the Application

```powershell
# Preferred when using the repo-pinned local .NET tool manifest
dotnet tool run aspire run

# Alternative using only the .NET SDK
dotnet run --project src/ViajantesTurismo.AppHost

# If you installed Aspire CLI globally or via the install script
aspire run
```

`aspire.cli` is pinned in `.config/dotnet-tools.json` as a **local .NET tool**, so the repository-safe command is
`dotnet tool run aspire run`. If you install Aspire globally or via the official install script, it adds a standalone
`aspire` command to your shell `PATH`, and then `aspire run` works directly. The `dotnet run` fallback resolves the Aspire
CLI at the `Aspire.Hosting.AppHost` package version through `AspireCliInvocationMode=DnxPinned`. Use `aspire update` to
update the AppHost packages and keep the version in the local tool manifest aligned.

**Access the application:**

- API and web endpoints are assigned dynamically by Aspire
- Aspire Dashboard: shown in terminal output when the app starts

For service-specific details, see:

- [AppHost README](../src/ViajantesTurismo.AppHost/README.md)
- [Admin API README](../src/ViajantesTurismo.Admin.Api/README.md)
- [Management Web README](../src/ViajantesTurismo.Management.Web/README.md)
