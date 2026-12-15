# ViajantesTurismo 🚴‍♂️🌍

[![CI](https://github.com/danigutsch/ViajantesTurismo/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/danigutsch/ViajantesTurismo/actions/workflows/ci.yml)
[![Secret Scan](https://github.com/danigutsch/ViajantesTurismo/actions/workflows/secret-scan.yml/badge.svg?branch=main)](https://github.com/danigutsch/ViajantesTurismo/actions/workflows/secret-scan.yml)
[![License](https://img.shields.io/github/license/danigutsch/ViajantesTurismo)](https://github.com/danigutsch/ViajantesTurismo/blob/main/LICENSE.txt)

A modern tourism agency application specialising in group bike tours around the world.

## Overview

ViajantesTurismo is a platform for operating and selling group bike tours. It combines Admin
and Catalog APIs, management and public Blazor frontends, and supporting services so teams can
manage tours, travellers, bookings, payments, and customer-facing tour content in one place.

## Contributor entry points

- [Set up and run locally](#getting-started).
- [Understand architecture and ownership](docs/architecture/README.md).
- [Review API contracts and client boundaries](docs/API_CLIENT_BOUNDARIES.md).
- [Choose and run tests](docs/TEST_GUIDELINES.md).
- [Follow CI and release governance](docs/ci/governance.md).
- [Prepare production operations](docs/operations/production-readiness.md).
- [Find detailed guidance](docs/README.md).

## Features

- **Tours and services**: Create tour packages, itineraries, and included service bundles.
- **Customer profiles**: Store traveller details, preferences, and operational notes.
- **Booking lifecycle**: Create bookings, choose room and bike options, apply discounts,
    and move reservations through confirm, cancel, and complete flows.
- **Pricing and payments**: Support BRL, EUR, and USD pricing, room supplements, bike
    rental options, and payment status tracking.
- **Admin surfaces**: Work through a resource-oriented API and a Blazor-based web
    frontend.
- **Public website content**: Publish Catalog-backed tour listings, detail pages, galleries,
    and localized editable content for customer-facing pages.

## Technology Stack

- **Application**: .NET 11, ASP.NET Core, Blazor Server, and .NET Aspire for the API,
    admin UI, orchestration, and observability.
- **Persistence**: Entity Framework Core with PostgreSQL for relational storage and
    migrations.
- **Quality**: xUnit v3 and Microsoft.Testing.Platform for unit, integration, behavior,
    and system testing.
- **Contracts**: OpenAPI for endpoint discovery and API exploration.

## Project Structure

```text
ViajantesTurismo/
├── src/            # Application, service, contract, and hosting projects
├── tests/          # Unit, contract, behavior, integration, system, and tooling tests
├── scripts/        # Repository-owned .NET tools and helper scripts
├── benchmarks/     # Maintained performance harnesses
└── docs/           # Canonical architecture, domain, workflow, and operations guidance
```

`ViajantesTurismo.slnx` is the current project inventory. The
[generated dependency map](docs/architecture/boundaries-and-dependencies.md) provides a refreshable
view of project relationships; avoid duplicating that volatile list in this README.

## Getting Started

### Prerequisites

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

### Quick Setup

The setup scripts stage the pinned SharedKernel candidate before they restore dependencies; the
[application consumption guide](docs/sharedkernel/development.md#stage-the-candidate) describes the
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

- ✅ Verify the exact .NET SDK version pinned in `global.json`
- ✅ Install a missing exact SDK side-by-side only when explicitly requested
- ✅ Build the CI tool from the pinned SharedKernel source and stage the pinned candidate
- ✅ Restore .NET dependencies (`dotnet restore --locked-mode`)
- ✅ Restore .NET local tools (`dotnet tool restore` - includes dotnet-ef, reportgenerator, Aspire CLI, and the
  SharedKernel tools `dotnet ci`, `dotnet repo`, `dotnet release`, `dotnet docs`,
  `dotnet browsermcp`, `dotnet codefix`, and `dotnet loadtest`)
- ✅ Verify PowerShell availability for Playwright browser installation
- ✅ Explain the Playwright browser install step (`dotnet ci install-playwright` after build)
- ✅ Detect optional PSScriptAnalyzer for PowerShell linting (both scripts check for it; the Bash script needs `pwsh`)
- ✅ Detect optional `k6` availability for `tests/performance/`
- ✅ Explain CI-owned linting and optional local commit validation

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

Local worktree convention:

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
execution. See [docs/local-tool-security.md](docs/local-tool-security.md).

Documentation link checks use `dotnet repo verify-links`, which scans the files
that the `links` section of `.config/sharedkernel-repo.json` selects. The check validates local Markdown and
selected text links and anchors, blocks GitHub issue and pull request references by URL, path, or bare
numeric shorthand in maintained docs, and avoids external URL probing in PR gating to keep lint stable.
`dotnet repo verify-references` applies the same issue and pull request reference rule to every tracked text
file that the `references` section selects; each exclusion there states why its files may hold references.

### Manual Setup (Alternative)

If you prefer manual setup or the automated script doesn't work:

```bash
# 1. Clone and navigate to repository
git clone https://github.com/danigutsch/ViajantesTurismo.git
cd ViajantesTurismo

# 2. Verify or explicitly install the exact SDK pinned in global.json
bash scripts/ensure-dotnet-sdk.sh
bash scripts/ensure-dotnet-sdk.sh --install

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
supports. On Ubuntu 26.04, set `PLAYWRIGHT_HOST_PLATFORM_OVERRIDE=ubuntu24.04-x64` (or `ubuntu24.04-arm64`)
as the repository's CI does for Playwright 1.65.2 (the version pinned in `Directory.Packages.props`). On other Linux
distributions (for example Ubuntu 25.10), browser download alone is not enough. Install the runtime libraries
manually before running system tests:

```bash
sudo apt-get update
sudo apt-get install -y libnspr4 libnss3 libasound2t64
```

See `setup-dev.ps1` or `setup-dev.sh` for detailed steps.

### Optional: Performance and Load Testing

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
`docs/file-and-stream-benchmark-baselines.md` for profiles, thresholds, tool behavior, security
defaults, and output details.

### Optional: Dev Containers

If you prefer a containerized development environment, the repository includes a
VS Code Dev Container configuration. `.devcontainer/on-create.sh` runs `setup-dev.sh`, which stages
the pinned SharedKernel candidate inside the container; it needs no library checkout or feed mount.
For prerequisites, lifecycle behavior, the shared local smoke command, and the minimum validation
checklist, see [docs/DEVCONTAINERS.md](docs/DEVCONTAINERS.md).

### Running the Application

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

- [AppHost README](src/ViajantesTurismo.AppHost/README.md)
- [Admin API README](src/ViajantesTurismo.Admin.Api/README.md)
- [Management Web README](src/ViajantesTurismo.Management.Web/README.md)

### Development Workflow

**Code Formatting:**

```powershell
dotnet format
```

**Run Tests:**

```powershell
# All tests in the solution
dotnet test --solution ViajantesTurismo.slnx

# Single project (recommended when iterating)
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests.Unit/ViajantesTurismo.Admin.Application.Tests.Unit.csproj
```

**Measure local validation timing:**

```bash
time dotnet test --solution ViajantesTurismo.slnx --no-restore
dotnet ci select
dotnet ci run --slice fast-validation-1
```

`run` writes per-phase timings to `TestResults/selection/execution-<slice>/phase-timings.tsv`.
See [docs/CODE_QUALITY.md](docs/CODE_QUALITY.md#local-validation-runtime) for recommended fast local paths.

**Run file scanning benchmarks:**

```powershell
dotnet run --project benchmarks/ViajantesTurismo.FileScanning.Benchmarks/ViajantesTurismo.FileScanning.Benchmarks.csproj -c Release -- --filter *FileScan*
```

**Run real Kestrel upload scanning benchmark:**

```powershell
dotnet loadtest run --scenario file-upload-scan
```

**Dependency graph and lock files:**

This repository commits `packages.lock.json` for reproducible NuGet restores, except for the libraries
listed in `lockExemptProjects` of `.config/sharedkernel-repo.json`, whose packages other locks already cover. After an intentional
NuGet, SDK, local-tool, or project-reference graph change—or a related rebase conflict—run:

```bash
dotnet tool restore
dotnet restore ViajantesTurismo.slnx --force-evaluate
dotnet restore ViajantesTurismo.slnx --locked-mode
```

These commands restore pinned local tools, regenerate NuGet locks, and verify locked restore. Review
the resulting lock-file diff, including resolved-version changes, before committing it with its
dependency inputs. They do not edit declared dependency versions, GitHub Actions, or container image
pins. See
[CONTRIBUTING.md](CONTRIBUTING.md#dependency-graph-and-lock-file-maintenance) for the canonical
workflow and rebase recovery steps.

**Run CI-Owned Quality Checks:**

```bash
shellcheck -- .devcontainer/*.sh scripts/*.sh setup-dev.sh
dotnet repo verify-text-encoding --root .
dotnet repo verify-line-endings --root .
dotnet repo verify-json --root .
dotnet repo verify-links --root .
dotnet repo verify-references --root .
dotnet repo verify-gherkin --root .
dotnet repo verify-msbuild-overrides --root .
dotnet repo verify --root .
dotnet docs verify --config docs/architecture/generated-diagrams.json
dotnet docs check --config docs/architecture/documentation-conformance.json
```

The CI Lint job runs these checks and the markdownlint action. Local contributors do not need to run
them unless they are debugging CI lint failures.

See [docs/CODE_QUALITY.md](docs/CODE_QUALITY.md) for tool configuration and linting usage,
[docs/TEST_GUIDELINES.md](docs/TEST_GUIDELINES.md) for testing strategy and patterns, and
[tests/README.md](tests/README.md) for coverage collection, MTP filtering, and test-project
specific guidance.

## Continuous Integration

Every pull request and push to `main` is validated by GitHub Actions. The main validation workflow
is `.github/workflows/ci.yml`, with additional governance workflows for dependency review, secret
scanning, workflow linting, and supplemental devcontainer checks.

Protected-branch governance also requires verified signed commits for merges to `main`.
This repository documents GPG as the recommended contributor signing path while still
accepting other GitHub-verified signature types. See
[CONTRIBUTING.md](CONTRIBUTING.md) and [docs/ci/governance.md](docs/ci/governance.md)
for the workflow details and merge-method constraints.

The required checks on `main` are documented in [docs/ci/governance.md](docs/ci/governance.md).
The main CI test slices preserve their required check names and use lightweight success paths when
path detection shows an expensive slice is not required. The repository-owned `Quality Gate`
aggregates coverage and enforces 90% coverage on changed executable lines and conditions.
See [quality gates](docs/ci/quality-gates.md) for analysis limitations.

To reproduce the core checks locally, run:

```powershell
dotnet build ViajantesTurismo.slnx
dotnet test --solution ViajantesTurismo.slnx
```

For CI internals and maintainer-facing policy — including workflow structure, docs-only
optimizations, artifact behavior, permissions, fork PR handling, branch protection, and
local quality-gate details — see [docs/ci/overview.md](docs/ci/overview.md).

## API Endpoints

The Admin API exposes resource-oriented endpoints for tours, customers, bookings, and
payments. When the application is running, OpenAPI is available at `/openapi/v1.json`.

Primary endpoint groups include:

- **Tours**: Tour packages, itineraries, and pricing data
- **Customers**: Traveller profiles and preferences
- **Bookings**: Creation plus confirm, cancel, and complete operations
- **Payments**: Payment recording and status tracking

For detailed domain and application guidance, see:

- [Domain Validation](docs/DOMAIN_VALIDATION.md) - Validation patterns and rules
- [Aggregates](docs/domain/AGGREGATES.md) - Business invariants and operations
- [Glossary](docs/domain/GLOSSARY.md) - Domain terminology and concepts
- [Configuration Standards](docs/CONFIGURATION.md) - Configuration classification, naming, validation, and documentation rules

## Architecture

This project follows **Clean Architecture** and **Domain-Driven Design** principles:

- **Domain Layer**: Entities, value objects, domain logic, business rules
- **Application Layer**: Mappers, query interfaces, application orchestration
- **Infrastructure Layer**: EF Core, database, external services
- **API Layer**: HTTP endpoints, DTOs, request/response handling
- **Web Layer**: Blazor UI, forms, user interactions

Key patterns:

- **CQRS**: Separate read (queries) and write (commands) operations
- **Result Pattern**: Explicit error handling without exceptions
- **Factory Methods**: Domain entities ensure a valid state from creation
- **Aggregate Roots**: Tour manages all Booking operations
- **AOT Compatibility**: Library projects prepared for Native AOT with trim analyzers enabled

See [docs/README.md](docs/README.md) for the documentation index,
[docs/architecture/README.md](docs/architecture/README.md) for the architecture map,
[docs/architecture/system-overview.md](docs/architecture/system-overview.md) for the top-level system
diagram and trust boundaries,
Native AOT Compatibility section in [docs/CODING_GUIDELINES.md](docs/CODING_GUIDELINES.md) for
Native AOT guidance, and [docs/ARCHITECTURE_DECISIONS.md](docs/ARCHITECTURE_DECISIONS.md) for
architecture decisions.

## Development

### Building the Solution

```powershell
dotnet build ViajantesTurismo.slnx
```

### Database Migrations

`dotnet tool run aspire run` applies the EF Core migrations to the local databases. Add a migration
with the project that owns the context:

```powershell
$project = "src/ViajantesTurismo.Admin.Infrastructure"
dotnet tool run dotnet-ef -- migrations add MigrationName `
    --project $project --startup-project $project --context AdminWriteDbContext
```

A deployment applies the migration bundles or SQL scripts that `aspire publish` writes. See
[src/ViajantesTurismo.DatabaseInitializer/README.md](src/ViajantesTurismo.DatabaseInitializer/README.md).

## Contributing

Contributions are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md) for the pull request workflow,
Conventional Commits policy, and local validation expectations.

## License

See [LICENSE.txt](LICENSE.txt) for details.

## Contact

**ViajantesTurismo** - Your gateway to unforgettable cycling adventures around the globe! 🚴‍♀️✨
