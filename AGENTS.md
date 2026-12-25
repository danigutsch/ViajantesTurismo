# AGENTS.md

Repository-wide agent instructions for ViajantesTurismo.

This file is intended to stay concise and cover only repository-wide guidance.
Use nested `AGENTS.md` files for scoped rules.

## Scope and precedence

- Applies to the entire repository.
- More specific `AGENTS.md` files override this file for their scope.
- Read the nearest applicable `AGENTS.md` before changing files in a subdirectory.

## Repository-wide coding rules

- Follow `docs/CODING_GUIDELINES.md` and `.editorconfig`.
- Use file-scoped namespaces, 4-space indentation, nullable reference types, and XML docs on public APIs.
- Use one top-level C# type per file for new or significantly refactored code.
- Do not append the `Async` suffix to method names.
- Omit `ViajantesTurismo` and `SharedKernel` from constant, type, and member names when their namespace already identifies the owner.
- Use named constants for production database schema names.
- Treat warnings as errors (`Directory.Build.props`).

## Architecture

- Respect Clean Architecture boundaries:
    - Domain: `src/ViajantesTurismo.Admin.Domain`
    - Application: `src/ViajantesTurismo.Admin.Application`
    - Infrastructure: `src/ViajantesTurismo.Admin.Infrastructure`
    - API: `src/ViajantesTurismo.Admin.Api`
- Keep business rules in the Domain layer; do not move them into API or infrastructure code.
- Grant `InternalsVisibleTo` only to test projects (`*Tests`, `*.Tests.*`), never to another library, host, or `*.Testing`
    project; give other projects a deliberate public API. See `docs/CODING_GUIDELINES.md#internal-members`.
- Add domain behavior when it names a real business rule for the current use case, even if only one
    caller needs it today; avoid speculative helper abstractions without a current use case.
- SharedKernel implementations live in the separate SharedKernel repository. Consume
  `PandaBear.SharedKernel.*` packages through the pinned local candidate workflow documented in
  `docs/sharedkernel/development.md`; do not restore application-owned copies of the library.
- Keep application-specific documentation and repository automation in the `ViajantesTurismo.*`
  projects. Reusable library changes belong in SharedKernel and require application compatibility
  validation before adoption.
- For consistency/audit findings, prove each actionable production gap with a failing test before any
    production code change. Do not change production code for such gaps until the failing test exists.

- When touching uploads, streams, `MemoryStream`, byte arrays, or binary parsing, use the `io-streams` skill and follow
  `docs/UPLOAD_AND_BINARY_DATA_GUIDELINES.md`.

## Build and validation

- Setup: `setup-dev.ps1` (Windows) or `setup-dev.sh` (Unix).
- Build: `dotnet build ViajantesTurismo.slnx`.
- Run app: `dotnet run --project src/ViajantesTurismo.AppHost`.
- Run tests: `dotnet test --solution ViajantesTurismo.slnx`.
- Single test project: `dotnet test --project <path-to-csproj>`.
- This repo uses xUnit v3 + Microsoft.Testing.Platform (MTP);
    prefer `--filter-class`, `--filter-method`, `--filter-namespace`, and `--filter-trait`
    over legacy VSTest filters.
- Commit messages must pass
    `dotnet ci verify-commit-message --file <path>`;
    use Conventional Commits, keep the header at or under 100 characters,
    and wrap every body line to 100 characters or less.
- Put test-host arguments after `--` when required.
- .NET formatting: `dotnet format`. CI gates `dotnet format ViajantesTurismo.slnx --no-restore --verify-no-changes` in the
    `validate / Format` job and requires 90% coverage of changed lines in `validate / Changed-code coverage`; run the format check before pushing and
    give every new branch a test. See `docs/ci/quality-gates.md`.
- Docs/scripts/spec quality checks run in the CI Lint job: shellcheck, markdownlint,
    `dotnet repo verify-text-encoding|verify-line-endings|verify-json|verify-links|verify-references`,
    `dotnet repo verify-gherkin|verify-dependabot|verify-msbuild-overrides|verify`, `dotnet repo baseline verify`,
    and `dotnet docs verify|check`.

## Local worktrees

- Agents should always work from repository-local Git worktrees under `.worktrees/` or, when the Claude Code tooling
    creates them, `.claude/worktrees/`. Both are local-only workspace areas ignored by Git at the repository root.
- Several sessions can share the repository: only remove worktrees and branches you created.
- Do not add committed documentation or code that depends on a specific `.worktrees/*` path.

## Common CI traps

- `tests/ViajantesTurismo.AppHost.Tests.Architecture/Repository/DocumentationCiTests.cs` runs the `Quality Gate` script from
    `.github/workflows/ci.yml`; changing that script (for example adding a required job result) needs the test updated.
- After changing `ci.yml`, refresh the generated diagrams:
    `dotnet docs generate --config docs/architecture/generated-diagrams.json`.
- A new rejection path in a document command handler needs its reason code allowed for that operation in
    `DocumentAuditRecord`; otherwise the audit write fails and hides the real result.
- Documentation must not contain bare `#NNN` issue references; the link check rejects them.
- Test conventions (Arrange/Act/Assert comments, no raw `ServiceProvider` in test methods) are in
    `docs/TEST_GUIDELINES.md`.

## Agent skills

- Repository skills live in `.agents/skills/<name>/SKILL.md`. `.claude/skills/<name>` is a relative symlink to the
    same folder for Claude Code; edit the canonical `.agents` copy.

## Aspire operations

This repository is set up to use Aspire. Aspire orchestrates the application and handles
dependencies, build/run orchestration, and resource lifecycle. Resources are defined in
AppHost code (for this repo, see `src/ViajantesTurismo.AppHost`).

### General recommendations

1. Before making changes, run the AppHost and inspect resource state to start from a known baseline.
2. Changes to AppHost model code require a restart to take effect.
3. Make incremental changes and re-run to validate.
4. Use Aspire diagnostics/logging/tracing capabilities before changing code.

### Running the application

- Preferred repository-safe command: `dotnet tool run aspire run`
- Notes from official CLI behavior:
    - `dotnet tool run aspire run` uses the repo-pinned `aspire.cli` local tool from `.config/dotnet-tools.json`.
    - `aspire run` builds the AppHost/resources, starts resources, launches dashboard,
        and prints endpoints.
    - If Aspire CLI is installed globally or via the official install script, `aspire run` also works directly.
    - If multiple AppHosts exist, specify with `--project <path-to-apphost-csproj>`.

### Checking resources and debugging

- Check resource status first.
- If a resource is unhealthy, restart that resource and inspect logs/traces.
- Prioritize diagnostics before code edits:
  1. Structured logs
  2. Console logs
  3. Traces
  4. Trace-structured logs

### Integrations

When adding a new resource/integration:

1. List available integrations first.
2. Prefer integration versions compatible with the repo’s Aspire AppHost SDK.
3. Read integration docs before implementing.

### AppHost and tooling notes

- If AppHost changes do not appear, restart `dotnet tool run aspire run` (or `aspire run` if using a global/script installation).
- Use `aspire update` when intentionally updating AppHost/related Aspire packages.
- Persistent containers can create state issues early in development; prefer resettable local flows.
- Do **not** install/use the obsolete Aspire workload.

### Official documentation

Always prefer official docs:

1. `https://aspire.dev`
2. `https://learn.microsoft.com/dotnet/aspire`
3. `https://nuget.org` (for integration package details)

## Problem-solving behavior

- When hitting a dead end or encountering an unfamiliar rule, tool, or error, **do not assume the cause**.
- Research online (official docs, source code, community forums) before proposing a fix.
- Never make speculative changes to code without understanding the actual rule logic or root cause.
- Ask clarifying questions when unsure rather than guessing.

## Key references

- `README.md` (consumer front door; the canonical tooling inventory is `docs/DEVELOPMENT_SETUP.md`)
- `CONTRIBUTING.md`
- `docs/DEVELOPMENT_SETUP.md`
- `docs/CODING_GUIDELINES.md`
- `docs/DOMAIN_VALIDATION.md`
- `docs/domain/RICH_DOMAIN_MODEL.md`
- `docs/DDD_ANALYZER_RULE_CATALOG.md`
- `docs/TEST_GUIDELINES.md`
- `docs/CODE_QUALITY.md`
- `docs/ARCHITECTURE_DECISIONS.md`
- `docs/adr/`
