# Main CI workflow

Operational details for the primary GitHub Actions workflow in
`.github/workflows/ci.yml`.

## Workflow jobs

The CI workflow runs on pull request activity (`opened`, `labeled` for explicit `ci:rerun`, `synchronize`,
`reopened`, and `ready_for_review`), every push to `main`, on merge queue checks
(`merge_group`), on a nightly `schedule`, and on `workflow_dispatch`. It defines multiple test slices, a version
calculation job, a solution build, a changed-code coverage gate, a lint job, and the shared change-detection gate.

The workflow-level concurrency policy cancels stale runs for non-`main` refs but preserves
in-flight `main` runs. This keeps pull request iteration responsive while ensuring the
protected branch keeps its post-merge validation history intact.

Selection, slice execution, OpenAPI generation, Playwright installation, symbol evidence,
changed-code coverage, dependency-review planning, and PR title validation run through `dotnet ci`,
built from the pinned SharedKernel source and configured by `.config/sharedkernel-ci.json`. GitHub
Actions owns scheduling, permissions, caching, and artifact transport.

All jobs use the repository `CI_UBUNTU_RUNNER` Actions variable.
Set that variable to the current repository CI baseline runner.

> **Note:** When `CI_UBUNTU_RUNNER` points to a preview hosted runner image, queue time
> and image behavior may be less stable than GA runner images.

### Calculate Version

| Attribute | Value |
| --- | --- |
| Job key | `calculate-version` |
| Job name | `Calculate Version` |
| Runner | Repository CI baseline |

For build-relevant changes, this job waits for selection, checks out full history, stages the pinned SharedKernel
candidate through `setup-ci-prerequisites`, restores the local tools, and runs
`dotnet release calculate` with its values passed through `env:`. The tool finds the latest `v*` SemVer tag when one exists;
otherwise it uses `0.1.0` as the base while the repository has no versioned release tags. It feeds
commit messages into `dotnet release compute` and exposes the calculated SemVer, release impact,
package version, assembly version, file version, informational version, base version, source tag, and
raw JSON as job outputs for later release workflow steps.

### Test slices

| Attribute | Value |
| --- | --- |
| Job key | `test-slices` |
| Job name | Matrix row `display_name` |
| Runner | Repository CI baseline |

One static matrix owns every Linux test slice. Each row declares its slice `id`, display name, and
timeout; the `id` values equal the `slices[].name` values of `.config/sharedkernel-ci.json`, and an
architecture test keeps them equal. Each row runs only when its `<id>_required` selection output is
`true`. The shared job then performs the same checkout, prerequisite setup, selection download, and
test execution for every row:

```bash
dotnet run --project "$SHAREDKERNEL_SOURCE/tools/SharedKernel.CI.Tool" -c Release --no-build -- \
  run --slice "$SLICE" --coverage --install-playwright \
  --playwright-dependencies "$PLAYWRIGHT_DEPENDENCIES" --github-summary "$GITHUB_STEP_SUMMARY"
```

`run` restores, builds, and tests the slice's selected test projects through one solution filter,
generates the slice's OpenAPI targets, installs the slice's Playwright browsers, and writes one
Cobertura report per test project. A failed row prints `dotnet --info` and every row uploads
`ci-test-slice-<id>-results`.

`strategy.fail-fast: false` keeps independent rows running when another row fails, preserving
their artifacts and diagnostics. The matrix does not set `max-parallel`, and `run` uses native MTP
module scheduling with no module-parallelism cap.

The two Fast Validation rows form one logical no-host/no-container lane. The `hosted-tests` row runs
`ViajantesTurismo.AppHost.Tests`, the one assembly that starts containers, AppHosts and browsers. The
matrix is an execution mechanism; [Slice membership](#slice-membership) owns the lane-selection policy.

### Build and Test

| Attribute | Value |
| --- | --- |
| Job key | `build-and-test` |
| Job name | `Build and Test` |
| Runner | Repository CI baseline |

This is the required non-secret aggregate in the `main` branch-protection rule. It waits for the
test-slice matrix before succeeding. The component rows remain parallel; the aggregate only reports
their combined result. It uses no analysis secrets and blocks a failing test slice on fork pull requests.

NuGet lock files (`packages.lock.json`) are committed for the projects in this repository, except the
lock-exempt libraries listed in `.config/sharedkernel-repo.json`, so
that CI can combine `actions/setup-dotnet` built-in caching with locked-mode restore. This
keeps the dependency graph reproducible across pull requests and merge commits while giving
the cache a stable key source.

Documentation-only changes skip the entire test matrix, version calculation, and solution build on
both pull requests and `main` pushes; selection builds only the CI tool. Required `Build and Test` and
`Quality Gate` still report successful results from validated selection evidence. `Lint` validates
Markdown, links, line endings, and metadata, and secret scanning still runs. Package READMEs, scripts,
unknown extensions, build inputs, and failed comparisons keep their full validation. Do not use
trigger-level `paths` or `paths-ignore` filters or commit-message skip annotations for required checks:
they can leave merge gates pending.

### Detect Changes

The required change classification is `dotnet ci select`, built from the pinned SharedKernel
source by `.github/actions/build-sharedkernel-tool` before any candidate is staged. It reads
`.config/sharedkernel-ci.json` and compares a base revision with the checkout:

| Event | Base |
| --- | --- |
| `pull_request` | the first parent of the pull request merge commit |
| `push` | `github.event.before` |
| `merge_group` | `github.event.merge_group.base_sha` |
| `schedule`, `workflow_dispatch` | none, so every test project is selected |

The nightly schedule therefore runs every slice on `main`. `select` classifies each changed path:
`fullValidation` patterns (workflows, actions, `.config`, build props and targets, the solution,
SDK and NuGet configuration, `scripts`, and `setup-dev.*`) select every test project; documentation
patterns (Markdown and images under `docs`, the root `README.md`, `AGENTS.md`, `CONTRIBUTING.md`,
`SECURITY.md`, `SUPPORT.md`, and `LICENSE.txt`, roadmap items, order, themes, and README,
`observability/README.md`, repository metadata files such as `CODEOWNERS` and `.gitignore`, the
test guides under `tests`, `tests/performance`, the documentation conformance and mediator topology
configurations, and editor settings) select nothing while every tracked build file is inert.
`testPaths` rules send the roadmap configuration, schemas and reconciliation to
`ViajantesTurismo.AppHost.Tests.Architecture`, `observability` configuration to the architecture and hosted tests, and
`tests/fixtures/media-accessibility` to `ViajantesTurismo.Catalog.Application.Tests.Unit`; any other path selects the test projects
that depend on its owning project through `ProjectReference`. A path without an owning project, an unreadable or
uncertain project graph, a missing or non-ancestor base,
and a changed project that no selected test project covers (`requireCoveringTests`) select every test project.

`alwaysSelected` adds `ViajantesTurismo.AppHost.Tests.Architecture` whenever a change selects any project.
The `fast-validation-1` slice generates the three OpenAPI targets. The Admin, Branding, and Catalog
contract projects restore the API projects for that generation.

Changes to `docs/architecture/generated-diagrams.json` select all three contract projects. Lint
verifies the endpoint route map against the checked-in Admin and Catalog OpenAPI documents.
The contract tests compare those documents with stock generation from the same application
revision and pinned candidate. Both checks must pass for route inventory configuration changes
that use OpenAPI evidence.

`select` writes `TestResults/selection/selection.json` with the reasons, a solution filter per
required slice, and `build.slnf`; the job uploads the directory as `ci-selection`, and the test rows
run the projects it lists. Changed-code coverage is checked against the reports of those selected
projects.

### Slice membership

`.config/sharedkernel-ci.json` lists every test project of the solution in exactly one slice;
`select` fails when a solution test project is unlisted or listed twice. A slice runs only its
selected test projects. Keep the five slices; a slice that selects nothing for a change reports
`<slice>_required=false`, and the matrix skip step reports success without restoring or running it.

Fast Validation is split into two fixed execution shards that share setup cost across two runners.
The `fast-validation-1` slice holds all three HTTP contract projects and generates the Admin,
Branding, and Catalog OpenAPI artifacts after its build. The `hosted-tests` slice installs the
Chromium headless shell. On the GitHub-hosted Ubuntu 26.04 image it uses the preinstalled browser
libraries and sets `PLAYWRIGHT_HOST_PLATFORM_OVERRIDE` to the Ubuntu 24.04 platform. The
system-dependency install stays enabled for other runner labels. The [timed hosted job] documented
several minutes downloading extra font packages from the Ubuntu mirror.

[timed hosted job]: https://github.com/danigutsch/ViajantesTurismo/actions/runs/44230316584/job/134553881791

Place a test project by the runtime it starts, not by its test count. Measure locally with
`dotnet ci run --slice <name>` and its phase timings before changing CI slice membership, and add a
lane only when that evidence shows a wall-clock win.

Fast-slice membership is intentionally stricter than "small test count." A project that starts an
AppHost, container, database, browser, queue, or other external dependency is dependency-heavy and
must not be added to the `fast-validation-*` slices. Prefer bundling tests that share a
slow dependency class into an existing dependency-heavy lane before adding another parallel job;
split only after CI timing data shows duplicated setup is cheaper than serial execution.

Dependency-graph changes—including NuGet, SDK, local-tool, project-reference, or dependency-related
rebase changes—must refresh committed `packages.lock.json` files with
`dotnet restore ViajantesTurismo.slnx --force-evaluate`, then
`dotnet restore ViajantesTurismo.slnx --locked-mode`. CI uses locked restore to reject drift; contributors
must review regenerated locks and follow the canonical
[dependency graph and lock-file maintenance workflow](../../CONTRIBUTING.md#dependency-graph-and-lock-file-maintenance).

> **Note:** The CI setup path works around a known SDK Linux dev-certs issue where
> `dotnet dev-certs https --trust` can exit with code 4 on Linux CI runners in SDK 10.0.103+
> builds. The setup action uses `|| true` to tolerate the non-zero exit and then sets
> `SSL_CERT_DIR=$HOME/.aspnet/dev-certs/trust` via `$GITHUB_ENV` so that .NET HTTP
> clients in the test run trust the per-user dev certificate.

### Quality Gate

| Attribute | Value |
| --- | --- |
| Job key | `quality-gate` |
| Job name | `Quality Gate` |
| Runner | Repository CI baseline |

The job requires successful change detection, test slices, and solution build. For build-relevant
pull requests and merge groups it builds the pinned CI tool from source, downloads the solution
build evidence and every `ci-test-slice-*-results` artifact, and runs one check:

```bash
dotnet run --project "$SHAREDKERNEL_SOURCE/tools/SharedKernel.CI.Tool" -c Release --no-build -- \
  coverage verify --report artifacts --base "$BASE_SHA" --symbols TestResults/symbol-evidence.json
```

`BASE_SHA` is the Detect Changes base. The check enforces `coverage.thresholdPercent` (90%) of the
changed executable lines and conditions of files that match `coverage.include` and no
`coverage.exclude` in `.config/sharedkernel-ci.json`, and uploads `TestResults/coverage-gate.json` as
`quality-evidence`. Missing or malformed evidence fails. Pushes, scheduled, and manual runs do not
enforce a changed-code threshold. Documentation-only changes use the lightweight success path.

This job requires no analysis secret and runs for fork pull requests.
See [quality gates](quality-gates.md) for analysis gaps, child-process coverage limitations,
and the required remote branch-protection transition.

### Lint

| Attribute | Value |
| --- | --- |
| Job key | `lint` |
| Job name | `Lint` |
| Runner | Repository CI baseline |

**Steps:**

Documentation-only and code changes run the same steps; the job does not wait for Detect Changes.

1. Checkout repository (`actions/checkout`, `persist-credentials: false`).
2. On pull requests, detect changed Markdown files and lint only that set with `tj-actions/changed-files` and `DavidAnson/markdownlint-cli2-action`.
3. On non-pull-request runs, lint the full repository Markdown scope with `DavidAnson/markdownlint-cli2-action` using the bundled Node.js runtime.
4. Stage the pinned candidate and restore local tools with `setup-ci-prerequisites`.
5. Install shellcheck from the runner's package feed and lint `.devcontainer/*.sh`, `scripts/*.sh`, and `setup-dev.sh` with `.shellcheckrc`.
6. Run `dotnet repo verify-text-encoding`, `verify-line-endings`, `verify-json`, `verify-links`, `verify-references`
   (no issue or pull request references in tracked text files), `verify-gherkin`, `verify-dependabot`,
   `verify-msbuild-overrides` (package versions only in `Directory.Packages.props` and a reason comment on every
   `NoWarn`), and `verify` (roadmap structure, schema, and reciprocal blocker links).
7. Run `dotnet docs verify` (generated-diagram drift) and `dotnet docs check` (documentation conformance).

## Workflow principles

Validation remains consolidated in one primary workflow: select changes, execute independent
slices, aggregate coverage, and report required checks. Repository-owned SDK analysis and
changed-code coverage need no hosted analysis credentials.

Pull-request validation and post-merge `main` validation serve separate purposes: the latter
checks the actual merged branch. Keep `merge_group` enabled and preserve in-flight `main` runs.
Never use `pull_request_target` to execute untrusted pull-request build or test code.

Workflow edits alone do not change branch protection; a maintainer updates required checks
only after the replacement passes.

For missing PR-context checks, see [Governance](governance.md#recovery-for-missing-pr-checks).

## Parallel solution-build evidence

`Solution Build` runs after change detection alongside test slices. It restores and builds the
complete solution, including projects outside test dependency graphs, runs `dotnet ci coverage
record-symbols`, and uploads `TestResults/symbol-evidence.json` with the Release PDBs under `src` as
`solution-build-evidence`. `Quality Gate` verifies those revision-bound symbols inside `coverage verify`;
it does not rebuild the full solution after tests. A changed file that no report lists passes only when
a recorded portable PDB maps no executable code to it.

The job saves the locked restore output and runs `dotnet ci verify-restore-warnings` on it before the build.
A high or critical NuGet vulnerability advisory (`NU1903`, `NU1904`) fails the job and names each package and version;
lower severities and other NuGet warnings stay advisory. Findings covered by an unexpired record in
`.github/ci-warning-exceptions.json` count as accepted instead. Restore itself is unchanged, so `--locked-mode`
still rejects drift.

### Warning Summary

Each required job writes a warning report with `dotnet ci warning-report` (or `verify-restore-warnings --report`)
and uploads it as a `warning-report-*` artifact: `Solution Build` reports restore and build, each test slice reports
`Tests <slice>`, and `Lint` reports `Lint`. A failed step is one blocking finding; a skipped step writes no report, so
"not run" never reads as "passed". The `Warning Summary` job downloads the reports and runs
`dotnet ci warning-summary`, which writes one table of blocking, advisory, and accepted totals per tool to the
job summary. It runs even when a required job failed, adds no annotations, and is not a merge gate: the blocking
jobs already fail their own checks.
