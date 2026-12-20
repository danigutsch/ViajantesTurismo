# Dev Container Configuration

This directory contains the configuration for developing ViajantesTurismo in a containerized environment using
 VS Code Dev Containers.

For contributor-facing usage guidance, see [../docs/DEVCONTAINERS.md](../docs/DEVCONTAINERS.md).

## Prerequisites

- [Docker Desktop](https://www.docker.com/products/docker-desktop) installed and running
- [Visual Studio Code](https://code.visualstudio.com/) with the
 [Dev Containers extension](https://marketplace.visualstudio.com/items?itemName=ms-vscode-remote.remote-containers)
- Network access to the container image registries, Dev Container Feature registry,
  `builds.dotnet.microsoft.com` (the only host `scripts/bootstrap-dotnet.sh` downloads the SDK metadata and archive
  from), `github.com` and
  `release-assets.githubusercontent.com` for the pinned SharedKernel source and candidate
  packages, `api.nuget.org`, and OS package feeds used by Dev Container Features

## What's Included

### Development Container

Ubuntu 26.04 LTS-based .NET container with the following tools installed via features:

- **Exact .NET SDK from `global.json`**: Installed by `on-create.sh` for the same toolchain as CI
- **Git**: Version control
- **Docker-in-Docker**: Run a Docker daemon inside the dev container for Aspire-managed resources

### VS Code Extensions

Essential extensions automatically installed:

- **C# Dev Kit**
- **C# Language Support**
- **.NET Aspire**: For managing distributed applications
- **Docker Tools**: Container management
- **EditorConfig**: Code style consistency
- **ShellCheck**: Shell script linting
- **PowerShell**: PowerShell script support
- **Markdownlint**: Markdown formatting

### Infrastructure

**Aspire manages all infrastructure** including:

- PostgreSQL database
- Redis cache
- Service discovery and orchestration

No additional database containers are configured in the dev container - Aspire handles everything
 when you run the AppHost.

## Getting Started

1. **Open in Dev Container**:
   - Open VS Code
   - Press `F1` and select "Dev Containers: Reopen in Container"
   - Wait for the container to build and initialize (first time may take several minutes)

2. **Verify Setup**:

   ```bash
   dotnet --version    # Should match global.json exactly
   git --version
   ```

3. **Run the Application**:

   ```bash
   # Preferred when using the repo-pinned local .NET tool manifest
   dotnet tool run aspire run

   # Alternative using only the .NET SDK
   dotnet run --project src/ViajantesTurismo.AppHost

   # If you installed Aspire CLI globally or via the install script
   aspire run
   ```

   The repository pins `aspire.cli` as a local .NET tool, so `dotnet tool run aspire run` works reliably inside a new
   dev container even when a standalone `aspire` command is not on `PATH`.

   The Aspire dashboard will open automatically, showing all running services and their dynamically assigned ports.

4. **Run Tests**:

   ```bash
   dotnet test
   ```

5. **Run the Shared Smoke Validation (Optional)**:

   ```bash
   dotnet repo verify-devcontainer --exec 'dotnet --version && git --version && docker version --format "{{.Server.Version}}"' --root .
   ```

   Run it on the host from the repository root. This runs the same non-interactive
   devcontainer smoke path used by `.github/workflows/devcontainer-smoke.yml` and writes
   logs to `TestResults/devcontainer-smoke`.

   Full mode adds the `INSTALL_PLAYWRIGHT_DEPENDENCIES` and `RUN_TEST_SLICES` values of
   that workflow as further `--exec` arguments: it installs Chromium's runtime libraries,
   selects every test project with `dotnet ci select`, and runs the slices of
   `.config/sharedkernel-ci.json` one after another with
   `dotnet ci run --slice <name> --install-playwright`. Running one slice at a time
   avoids all-solution test concurrency flakes.

## Port Forwarding

Aspire assigns all ports dynamically. VS Code will automatically detect and forward ports as services start. You can
 view forwarded ports in the "Ports" panel.

## Configuration Files

- **`devcontainer.json`**: Main dev container configuration with features, extensions, and settings
- **`post-create.sh`**: Automated setup script that runs after container creation
- **`README.md`**: This file

## Customization

### Adding Extensions

Edit `.devcontainer/devcontainer.json` and add extension IDs to the `extensions` array:

```json
"extensions": [
  "publisher.extension-id"
]
```

### Environment Variables

Environment variables are pre-configured in `devcontainer.json`:

- `DOTNET_CLI_TELEMETRY_OPTOUT=1`: Disable telemetry
- `DOTNET_NOLOGO=1`: Suppress .NET welcome message
- `ASPNETCORE_ENVIRONMENT=Development`: Set environment
- `DOTNET_WATCH_RESTART_ON_RUDE_EDIT=1`: Enable hot reload for breaking changes
- `SSL_CERT_DIR`: Includes the trust folder of the ASP.NET Core development certificate, so OpenSSL clients trust it

## Performance Optimizations

### NuGet Package Cache

The dev container keeps NuGet packages in a named Docker volume (`viajantesTurismo-nuget-packages`, mounted at
`/home/vscode/.nuget/packages`), not in your host's NuGet folder, so packages survive a rebuild without re-downloading:

- A second named volume (`viajantesTurismo-aspnet`) persists `/home/vscode/.aspnet`
- A third (`viajantesTurismo-build-output`) holds the `.build` output

### Post-Create Script

On first container creation, the `post-create.sh` script automatically:

1. Restores NuGet packages (`dotnet restore ViajantesTurismo.slnx --locked-mode`)
2. Builds the solution to verify everything works (skip with `DEVCONTAINER_VERIFY_BUILD=0`)

The .NET local tools are restored earlier, by `setup-dev.sh`, which `on-create.sh` runs.

Before that happens, `.devcontainer/on-create.sh` verifies the exact SDK pinned in `global.json`.
When the base image does not already provide it, the script installs that SDK under
`/home/vscode/.dotnet` and the companion lifecycle scripts source that fallback environment. It then
runs `setup-dev.sh`, which stages the pinned SharedKernel candidate and restores dependencies and
local tools.

## Troubleshooting

### Container Build Fails

1. Ensure your container runtime is running
2. Try rebuilding without cache: `F1` → "Dev Containers: Rebuild Container Without Cache"

### Aspire Services Won't Start

- Ensure Docker access from the dev container is working: run `docker ps` in the dev container terminal
- Check your container runtime has enough resources allocated
- Rebuild the dev container after changing `.devcontainer/devcontainer.json` so the inner Docker daemon is reprovisioned

### Performance Issues on Windows

- Allocate more resources to your container runtime
- The NuGet package volume significantly improves restore performance

## Working Outside the Container

The dev container is optional. You can develop on your host machine if you have:

- Exact .NET SDK from `global.json` installed
- A container runtime running (for Aspire)

Aspire will work the same way whether inside or outside the container.

## Additional Resources

- [Dev Containers Documentation](https://code.visualstudio.com/docs/devcontainers/containers)
- [.NET Aspire Documentation](https://learn.microsoft.com/dotnet/aspire/)
- [Docker Documentation](https://docs.docker.com/)
