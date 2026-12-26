# Main CI workflow

Operational details for the primary GitHub Actions workflow in
`.github/workflows/ci.yml`.

## Workflow jobs

The CI workflow runs on pull request activity (`opened`, `labeled` for explicit `ci:rerun`, `synchronize`,
`reopened`, and `ready_for_review`), every push to `main`, on merge queue checks
(`merge_group`), on a nightly `schedule`, and on `workflow_dispatch`. It calls the SharedKernel
selection and validation workflows, reports their result in the two required aggregates, and runs the `Lint` job.

The workflow-level concurrency policy cancels stale runs for non-`main` refs but preserves
in-flight `main` runs. This keeps pull request iteration responsive while ensuring the
protected branch keeps its post-merge validation history intact.

Selection, slice execution, OpenAPI generation, Playwright installation, the Release build, formatting, symbol
evidence, and changed-code coverage are jobs of SharedKernel's `ci-selection-reusable.yml` and `ci-reusable.yml`,
called at the pinned library revision with the candidate staged and configured by `.config/sharedkernel-ci.json`. The
[SharedKernel reference](https://github.com/danigutsch/PandaBear.SharedKernel/blob/main/docs/ci/reusable-workflows.md#validation)
describes their jobs, inputs and artifacts. This repository owns the triggers, the configuration, the `Lint` job, and two
scripts that run inside the shared jobs:

| Script | Runs in | Does |
| --- | --- | --- |
| `.github/ci/prepare-slice.sh` | Each test job, before the slice | Restores the local tools and trusts the HTTPS developer certificate. For `hosted-tests` it stages the pinned WCAG browser engine and keeps the test attempt diagnostics in the evidence directory of the slice. |
| `.github/ci/post-build.sh` | The build job, after the Release build | Runs `dotnet ci verify-restore-warnings` on the restore log, `dotnet release verify-lock-coverage`, and the governed constant check. A selective run builds the rest of the solution first, because the check reads every production project. |
| `.github/ci/code-metrics.sh` | The metrics job, after a Release build without analyzers | Scans the production code metrics of every production project, or of the affected ones in a selective run. |

All jobs use the repository `CI_UBUNTU_RUNNER` Actions variable.
Set that variable to the current repository CI baseline runner.

> **Note:** When `CI_UBUNTU_RUNNER` points to a preview hosted runner image, queue time
> and image behavior may be less stable than GA runner images.

### Selection

The `selection` job calls `ci-selection-reusable.yml`, which runs `dotnet ci resolve-base` and `dotnet ci select` with the
CI tool built from the pinned SharedKernel revision. `select` reads `.config/sharedkernel-ci.json` and compares a base
revision with the checkout:

| Event | Base |
| --- | --- |
| `pull_request` | the first parent of the pull request merge commit |
| `push` | `github.event.before` |
| `merge_group` | `github.event.merge_group.base_sha` |
| `schedule`, `workflow_dispatch` | none, so every test project is selected |

The nightly schedule therefore runs every slice on `main`. `select` classifies each changed path:

- `fullValidation` patterns select every test project: the CI configuration, the candidate pin, the local tool
  manifest, the governed literal and service boundary lists that every project compiles with, build props and targets,
  the solution, SDK and NuGet configuration, and `setup-dev.*`. A `Directory.Packages.props` change that only changes
  package versions builds every project and runs the test projects whose `packages.lock.json` changed.
- `documentation` patterns select nothing while every tracked build file is inert: Markdown and images under `docs`, the
  root `README.md`, `AGENTS.md`, `CONTRIBUTING.md`, `SECURITY.md`, `SUPPORT.md`, and `LICENSE.txt`, roadmap items, order,
  themes, and README, `observability/README.md`, repository metadata files such as `CODEOWNERS` and `.gitignore`, the test
  guides under `tests`, `tests/performance`, the documentation conformance and mediator topology configurations, and
  editor settings.
- `testPaths` rules send a file to the test projects that read it. `.github`, the shell and PowerShell scripts under
  `scripts`, and the policy files of `.config` (`sharedkernel-repo.json`, `test-taxonomy.json`, `code-metrics`, and the
  consumer verification, security baseline, k6, hosted browser state, and terminology files) run
  `ViajantesTurismo.AppHost.Tests.Architecture`, which holds the workflow and configuration contract tests; `Lint` and
  the build job check the same files with their verifiers on every build-relevant change. The roadmap configuration,
  schemas and reconciliation run the same project, `observability` configuration runs it with the hosted tests, and
  `tests/fixtures/media-accessibility` runs `ViajantesTurismo.Catalog.Application.Tests.Unit`.
- Any other path selects the test projects that depend on its owning project through `ProjectReference`. A path without
  an owning project, an unreadable or uncertain project graph, a missing or non-ancestor base, and a changed project that
  no selected test project covers (`requireCoveringTests`) select every test project.

`alwaysSelected` adds `ViajantesTurismo.AppHost.Tests.Architecture` whenever a change selects any project.
The `fast-validation-1` slice generates the three OpenAPI targets. The Admin, Branding, and Catalog
contract projects restore the API projects for that generation.

Changes to `docs/architecture/generated-diagrams.json` select all three contract projects. Lint
verifies the endpoint route map against the checked-in Admin and Catalog OpenAPI documents.
The contract tests compare those documents with stock generation from the same application
revision and pinned candidate. Both checks must pass for route inventory configuration changes
that use OpenAPI evidence.

`select` writes `TestResults/selection/selection.json` with the reasons and a solution filter per required slice; the
job uploads the directory as `selection-and-reasons` and the compiled CI tool as a second artifact, and the other jobs
run from both. Changed-code coverage is checked against the reports of the selected projects.

### Validation

The `validate` job calls `ci-reusable.yml` with the outputs of the selection. Its jobs run in parallel:

| Check | Does |
| --- | --- |
| `validate / Test (<slice>)` | Runs `.github/ci/prepare-slice.sh`, then `dotnet ci run --slice <slice> --coverage --install-playwright`, and uploads `validation-<slice>-evidence`. One job runs for each slice with a selected test project. |
| `validate / Build` | Restores the solution in locked mode and builds it in Release, or the affected projects of a selective run. It records symbol evidence for a pull request or a merge group, then runs `.github/ci/post-build.sh`. |
| `validate / Metrics` | Restores the solution in locked mode, builds it or the affected projects in Release without analyzers, and runs `.github/ci/code-metrics.sh`. It runs beside the build job, which reports the diagnostics. |
| `validate / Format` | Runs `dotnet ci verify-format` on a selective run and `dotnet format ViajantesTurismo.slnx --verify-no-changes` otherwise. |
| `validate / Changed-code coverage` | For a pull request or a merge group, runs `dotnet ci coverage verify` on the evidence of the test jobs and the symbols of the build. |
| `validate / Require every selected job` | Fails unless every job above has the result that the selection calls for. |

`run` restores, builds, and tests the slice's selected test projects through one solution filter, generates the slice's
OpenAPI targets, installs the slice's Playwright browsers, and writes one Cobertura report per test project. The test
jobs do not fail fast and `run` uses native MTP module scheduling with no module-parallelism cap. Each test job has 30
minutes.

Changed-code coverage enforces `coverage.thresholdPercent` (90%) of the changed executable lines and conditions of
files that match `coverage.include` and no `coverage.exclude` in `.config/sharedkernel-ci.json`, and uploads
`TestResults/coverage-gate.json` as `coverage-gate-evidence`. Missing or malformed evidence fails. A changed file that
no report lists passes only when a recorded portable PDB maps no executable code to it. Pushes, scheduled, and manual
runs do not enforce a changed-code threshold.

The build job fails on a high or critical NuGet vulnerability advisory (`NU1903`, `NU1904`) in its restore log and
names each package and version; lower severities and other NuGet warnings stay advisory. Because
`Directory.Build.props` sets `TreatWarningsAsErrors`, restore itself reports these advisories as errors (see the
[NuGet audit policy](../FOSS_COMPLIANCE.md#nuget-audit-policy)), and `--locked-mode` still rejects drift. An unexpired
record in `.github/ci-warning-exceptions.json` changes only how `verify-restore-warnings` classifies a finding. The file
currently holds no records, and the repository does not use `NuGetAuditSuppress` or `WarningsNotAsErrors` to pass a
restore with an advisory. The production code metrics scan covers every project under `src` and `scripts` on a full
run and the affected ones on a selective run.

### Build and Test and Quality Gate

| Attribute | Value |
| --- | --- |
| Job keys | `build-and-test`, `quality-gate` |
| Job names | `Build and Test`, `Quality Gate` |
| Runner | Repository CI baseline |

These are the required non-secret aggregates in the `main` ruleset. Each succeeds only when the selection and the
`validate` call succeeded, so both report the tests, the build, formatting, and changed-code coverage. They use no
analysis secrets and block a failing job on fork pull requests.

NuGet lock files (`packages.lock.json`) are committed for the projects in this repository, except the
lock-exempt libraries listed in `.config/sharedkernel-repo.json`, so
that CI can combine `actions/setup-dotnet` built-in caching with locked-mode restore. This
keeps the dependency graph reproducible across pull requests and merge commits while giving
the cache a stable key source.

Documentation-only changes start no test, build, or format job on both pull requests and `main` pushes; selection
builds only the CI tool. `Build and Test` and `Quality Gate` still report success from the validated selection
evidence. `Lint` validates Markdown, links, line endings, and metadata, and secret scanning still runs. Package READMEs,
unknown extensions, build inputs, and failed comparisons keep their full validation. Do not use
trigger-level `paths` or `paths-ignore` filters or commit-message skip annotations for required checks:
they can leave merge gates pending.

### Slice membership

`.config/sharedkernel-ci.json` lists every test project of the solution in exactly one slice;
`select` fails when a solution test project is unlisted or listed twice. A slice runs only its
selected test projects. Keep the three slices (`fast-validation-1`, `fast-validation-2`, and `hosted-tests`). A slice
without a selected test project has no test job. The two Fast Validation slices form one logical
no-host/no-container lane; `hosted-tests` runs `ViajantesTurismo.AppHost.Tests`, the one assembly that starts
containers, AppHosts and browsers.

Fast Validation is split into two fixed execution shards that share setup cost across two runners.
The `fast-validation-1` slice holds all three HTTP contract projects and generates the Admin,
Branding, and Catalog OpenAPI artifacts after its build. The `hosted-tests` slice installs the
Chromium headless shell. On the GitHub-hosted Ubuntu 26.04 image it uses the preinstalled browser
libraries (`playwright-dependencies` is `false` for that runner label); Playwright 1.65.2 supports Ubuntu 26.04
natively, so no platform override applies. The system-dependency install stays enabled for other runner labels. The [timed hosted job] documented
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
> builds. `.github/ci/prepare-slice.sh` uses `|| true` to tolerate the non-zero exit and then sets
> `SSL_CERT_DIR=$HOME/.aspnet/dev-certs/trust` via `$GITHUB_ENV` so that .NET HTTP
> clients in the test run trust the per-user dev certificate.

### Lint

| Attribute | Value |
| --- | --- |
| Job key | `lint` |
| Job name | `Lint` |
| Runner | Repository CI baseline |

**Steps:**

Documentation-only and code changes run the same steps; the job does not wait for the selection. It holds the checks
that only this repository needs.

1. Checkout repository (`actions/checkout`, `persist-credentials: false`).
2. On pull requests, detect changed Markdown files and lint only that set with `tj-actions/changed-files` and `DavidAnson/markdownlint-cli2-action`.
3. On non-pull-request runs, lint the full repository Markdown scope with `DavidAnson/markdownlint-cli2-action` using the bundled Node.js runtime.
4. Set up the SDK and stage the pinned candidate with SharedKernel's `setup-dotnet-tool` and `stage-candidate` actions, restore
   the local tools, and run `dotnet repo verify-action-pins` against the action pin manifest of the pinned revision.
5. Install shellcheck from the runner's package feed and lint `.devcontainer/*.sh`, `.github/ci/*.sh`, `scripts/*.sh`, and `setup-dev.sh` with `.shellcheckrc`.
6. Run `dotnet repo verify-text-encoding`, `verify-line-endings`, `verify-json`, `verify-links`, `verify-references`
   (no issue or pull request references in tracked text files), `verify-gherkin`, `verify-dependabot`,
   `verify-msbuild-overrides` (package versions only in `Directory.Packages.props` and a reason comment on every
   `NoWarn`), and `verify` (roadmap structure, schema, and reciprocal blocker links).
7. Run `dotnet docs verify` (generated-diagram drift), `dotnet docs check` (documentation conformance), and the mediator
   topology check, which builds `ViajantesTurismo.Admin.Api` with `GenerateMediatorTopology`.
8. Build the file-based observability scripts under `observability/tests`.

## Workflow principles

Validation remains consolidated in one primary workflow: select changes, execute independent
slices, aggregate coverage, and report required checks. The generic jobs live in SharedKernel; this repository keeps
triggers, configuration and its own steps. Repository-owned SDK analysis and
changed-code coverage need no hosted analysis credentials.

Pull-request validation and post-merge `main` validation serve separate purposes: the latter
checks the actual merged branch. Keep `merge_group` enabled and preserve in-flight `main` runs.
Never use `pull_request_target` to execute untrusted pull-request build or test code.

Workflow edits alone do not change branch protection; a maintainer updates required checks
only after the replacement passes.

For missing PR-context checks, see [Governance](governance.md#recovery-for-missing-pr-checks).
