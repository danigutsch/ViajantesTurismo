# Supplemental workflows

This document covers the repository's governance and environment-parity workflows that run
outside the main `.github/workflows/ci.yml` validation path.

For the current repository-wide CI tool acquisition baseline, see
[`security-hardening.md`](security-hardening.md).

For the repository-wide workflow trust model, see
[`trust-boundaries.md`](trust-boundaries.md).

Supplemental GitHub-hosted Linux workflows use the repository `CI_UBUNTU_RUNNER`
Actions variable. Set that variable to the current repository CI baseline runner.

> **Note:** When `CI_UBUNTU_RUNNER` points to a preview hosted runner image, queue time
> and image behavior may be less stable than GA runner images.

## Dependency review workflow

A separate workflow (`.github/workflows/dependency-review.yml`) runs the
`actions/dependency-review-action` on every pull request and on merge queue checks
(`merge_group`). It scans manifest and lock file changes for newly introduced
vulnerabilities and fails the check when severity is `moderate` or higher.

This workflow is intentionally separate from the main CI workflow so that its required
check status does not interfere with path-based optimizations in the CI workflow.

The action natively understands `merge_group` payloads, so the same required check name
continues to report correctly when merge queue is enabled.

## Actionlint workflow

A separate workflow (`.github/workflows/actionlint.yml`) runs Actionlint for changes to
`.github/workflows/**` and `.github/actions/**`.

### Actionlint

| Attribute | Value |
| --- | --- |
| Workflow file | `.github/workflows/actionlint.yml` |
| Primary job name | `Actionlint` |
| Runner | Repository CI baseline |
| Merge gate | Not required |

**Steps:**

1. Checkout repository (`actions/checkout`).
2. Install `shellcheck`.
3. Download the pinned `actionlint` release, verify its checksum, and install it locally.
4. Run `actionlint` against workflow files and local composite actions.

A newer run for the same pull request cancels the run in progress, so a superseded push releases
its runner. Runs for `main` and manual runs each have their own concurrency group. They are never
cancelled or queued behind each other, so every commit on `main` keeps its own result.

This workflow is intentionally lightweight and targeted. It complements the main CI
workflow by catching workflow syntax, expression, and embedded shell mistakes before a
workflow edit breaks the repository's primary validation path.

## Secret scan workflow

A separate workflow (`.github/workflows/secret-scan.yml`) runs lightweight repository
secret scanning using the pinned `gitleaks` release binary.

### Secret Scan

| Attribute | Value |
| --- | --- |
| Workflow file | `.github/workflows/secret-scan.yml` |
| Primary job name | `Secret Scan` |
| Runner | Repository CI baseline |
| Merge gate | Required |

**Steps:**

1. Checkout repository (`actions/checkout`).
2. Download the pinned `gitleaks` release, verify its checksum, and install it locally.
3. Scan the working tree for potential secrets and produce a SARIF report.
4. Upload the SARIF file as a regular workflow artifact from the read-only scan job.
5. Publish SARIF results to GitHub code scanning from a dedicated follow-up job that has
   `security-events: write`.
6. Skip the code-scanning upload for fork pull requests where the token cannot write
   `security-events`, while still preserving the artifact.
7. Fail the scan job if potential secrets are detected.

This workflow is intentionally separate from the main CI workflow because secret scanning
is a repository-governance concern rather than an application build/test concern. Keeping
it separate preserves a clear failure signal without duplicating the main validation
pipeline.

For pull requests from forks, GitHub downgrades `GITHUB_TOKEN` permissions and does not
allow the workflow to publish code-scanning SARIF results with `security-events: write`.
The scan job keeps the SARIF file as a normal artifact, and the dedicated upload job is
skipped in that case. This also keeps least-privilege boundaries tighter because the
scan/install path itself only needs read-only repository access.

Unlike the path-scoped governance workflows, `Secret Scan` is a good merge-gate candidate
because it runs on all pull requests and pushes to `main`, has a low runtime cost, and
protects against a high-impact failure mode that should block merges when detected.

`Secret Scan` also runs on `merge_group` so a required merge-queue build reports the same
check name instead of stalling on a missing governance result.

## Mutation testing workflow

`.github/workflows/mutation-testing.yml` runs `dotnet ci run-mutation-tests`, the Stryker.NET targets listed in
`.config/sharedkernel-ci.json`. It runs on pull requests that touch a mutated project, its unit tests or the mutation
configuration, on every push to `main`, weekly, and on manual dispatch. A target whose mutation score is below its
`thresholds.break` fails the job. The job installs the pinned `dotnet-stryker` version from nuget.org at run time and
uploads the Stryker reports as an artifact. See [Mutation Testing](../MUTATION_TESTING.md) for the targets and floors.

## Devcontainer smoke workflow

A separate workflow (`.github/workflows/devcontainer-smoke.yml`) runs supplemental
devcontainer validation on a weekly schedule, on a monthly deeper-validation schedule, on
manual dispatch, and on pushes to `main` that touch `.devcontainer/**`, the workflow file,
`global.json`, or `setup-dev.sh`. Candidate pins, NuGet inputs, local tool manifests, and
composite actions are covered by the weekly schedule.

### Devcontainer Smoke

| Attribute | Value |
| --- | --- |
| Workflow file | `.github/workflows/devcontainer-smoke.yml` |
| Primary job name | `Devcontainer Smoke` |
| Runner | Repository CI baseline |
| Merge gate | Not required |

**Steps:**

1. Choose a validation mode. This step needs no checkout, so it runs first.
   - Pushes and the weekly schedule (Mondays, 06:00 UTC) use the smoke path.
   - The monthly schedule (the first of a month, 06:00 UTC) and manual full runs use the deeper mode.
   - Both schedules start when the first of a month is a Monday. The deeper mode already includes the
     smoke check, so the weekly run skips every later step and only the monthly run starts a
     devcontainer. The weekly run decides this from the UTC date of the runner.
   - A schedule the step doesn't know fails the run. Change the `cron` values and the step together.
2. Checkout repository (`actions/checkout`, `persist-credentials: false`).
3. Stage the pinned candidate on the host and restore local tools with `setup-ci-prerequisites`.
4. Run `dotnet repo verify-devcontainer`. It builds the devcontainer, runs lifecycle hooks,
   and runs each `--exec` command inside the container before cleanup:
   - smoke mode: `VERIFY_TOOLCHAINS` checks .NET, Git, and Docker access;
   - deeper mode: `VERIFY_TOOLCHAINS`, then `INSTALL_PLAYWRIGHT_DEPENDENCIES` and `RUN_TEST_SLICES`,
     which run every CI slice one after another with `dotnet ci run`.
5. Upload `devcontainer-smoke-logs` (`TestResults/devcontainer-smoke`) when the workflow fails.

This workflow is intentionally supplemental rather than required. It is meant to catch
environment drift in the repository's containerized developer path without running on every
pull request or expanding the required merge gate for ordinary application changes.
That trade-off means a devcontainer regression can now reach `main` before the scheduled,
manual, or post-merge smoke run catches it, and a candidate or package change that breaks only the
container waits for the weekly run.

Because the workflow now uses the same script contributors can run locally, failures are
more reproducible and devcontainer changes only need to update one smoke-validation path.
The weekly cadence keeps the low-cost baseline fresh, while the monthly full run checks that
the complete in-container test suite still works without paying that cost every week.
The current optimization stance is intentionally conservative: the workflow keeps a pinned
Dev Container CLI path, but broader startup work stays deferred unless devcontainer latency
becomes a demonstrated contributor pain point.

## Roadmap maintenance workflow

A manual workflow (`.github/workflows/roadmap-maintenance.yml`) reconciles GitHub execution state
into `roadmap/` changes and opens a reviewable pull request. It never writes to `main`.

### Roadmap Maintenance

| Attribute | Value |
| --- | --- |
| Workflow file | `.github/workflows/roadmap-maintenance.yml` |
| Job names | `Plan Roadmap Maintenance`, `Apply Roadmap Maintenance` |
| Runner | Repository CI baseline |
| Merge gate | Not required |
| Trigger | `workflow_dispatch` with one boolean input, `apply_changes` (default `false`) |

The read-only Plan job writes an integrity-bound plan and uploads it with one-day retention.
Apply runs only when `apply_changes` is set and the plan has changes. It uses the protected
`roadmap-maintenance` environment.

After the repository tool is set up, and before Apply downloads the plan, writes files or mints
the GitHub App token, Apply runs:

```bash
dotnet repo github verify-environment-protection \
  --repository "$GITHUB_REPOSITORY" \
  --environment roadmap-maintenance
```

The command reads the environment with one GET request and fails the job unless all of these
hold:

- the response names exactly `roadmap-maintenance`;
- `can_admins_bypass` is explicitly `false`;
- there is exactly one required reviewer rule, listing at least one valid user or team.

A non-200 response, a malformed or oversized response, or a request timeout also fails the job.
The check runs after GitHub admits the job, so it confirms the settings in force when the plan is
used. The step sends no token. Anonymous requests are rate limited per runner address, and a
rate-limited response fails Apply rather than skipping the check.

The check does not inspect prevent self-review. A sole maintainer can be the required reviewer
and approve their own run. Turning on prevent self-review would leave nobody able to approve
until a second reviewer is added.

### Owner actions before protected Apply

1. Configure a required reviewer on the `roadmap-maintenance` environment. The sole maintainer
   is enough. Leave prevent self-review off.
2. Turn off "Allow administrators to bypass configured protection rules" for that environment.
3. Approve the sandbox scope for one Apply dispatch: the transitions in the reviewed plan, the
   GitHub App permissions and the expected roadmap-only pull request.
4. Run the hosted checks: dispatch with `apply_changes: false` and confirm Plan passes and
   Apply is skipped, then dispatch the approved Apply. Confirm the environment review, the App
   token's permissions, branch protection and the generated pull request's CI.

Until steps 1 and 2 are done, Apply fails at the protection check before it reads the plan.
[GitHub environments](https://docs.github.com/en/actions/reference/workflows-and-actions/deployments-and-environments) ·
[Get an environment](https://docs.github.com/en/rest/deployments/environments#get-an-environment)

## Release prep workflow

A separate workflow (`.github/workflows/release-prep.yml`) validates the versioned Aspire resource
model without deploying, tagging, or publishing. It runs on relevant pull-request changes, including
changes to the governed migration SQL, and on manual dispatch.

### Release Prep

| Attribute | Value |
| --- | --- |
| Workflow file | `.github/workflows/release-prep.yml` |
| Primary job name | `Resource Model Validation` |
| Runner | Repository CI baseline |
| Merge gate | Not required |

**Dry-run steps:**

1. Checkout full history so version calculation can inspect tags and commits.
2. Verify the governed migration SQL. For the `Baselines/PostgreSql` and `Expansions/PostgreSql`
   folders of `src/ViajantesTurismo.MigrationService`, the step hashes every `*.sql` file and
   compares the sorted result with the folder's `SHA256SUMS`. A changed script, a script missing from
   the manifest, a manifest row without its file, a manifest path outside the folder, or a symbolic
   link fails the job before anything is restored or exported.
3. Stage the pinned SharedKernel candidate and restore application dependencies and local tools
   through the shared CI prerequisite action.
4. Run the pinned `dotnet release calculate` tool to calculate the application version.
5. Run the pinned `aspire do publish-manifest` command with the computed version and source revision
   to export `artifacts/aspire/release-prep/aspire-manifest.json`.
6. Require a nonempty manifest and upload that exact file for review.

The manifest records the application resource model; it does not build deployment images or prove
deployment readiness. No compute environment is configured, so the generic `aspire publish` pipeline
would produce no deployment artifacts. The built-in manifest export provides explicit model evidence
without adding a deployment provider. See the official
[manifest example](https://aspire.dev/integrations/custom-integrations/hosting-integrations/#publishing-and-resource-expressions).

The existing CI workflow remains the application build/test gate. Release Prep does not pack
SharedKernel packages, generate library release metadata, create tags, or publish packages. The manual
`prepare_stable` input selects stable version calculation only.
Library release and API validation belong to the
[standalone library](https://github.com/danigutsch/PandaBear.SharedKernel); application adoption follows
[the consumer compatibility workflow](../sharedkernel/development.md#adopt-a-library-change).

### Aspire Release Integration Boundary

Release workflows should reuse the same `calculate` output. AppHost code stays the
orchestration model and receives precomputed values from the workflow; it must not inspect Git tags or
commit history itself.

A future application deployment workflow must configure a compute environment before claiming
deployment-ready output. For application container publishing, pass the computed release version into
`aspire publish` and map
it to Aspire's container hooks documented in `src/ViajantesTurismo.AppHost/README.md`:

1. Convert selected project resources with `PublishAsDockerFile(...)` during publish mode.
2. Apply the computed `package_version` image tag with `WithImageTag(...)`.
3. Apply workflow-owned registry settings with `WithImageRegistry(...)` or push options when needed.
4. Pass `ComputedInformationalVersion` into the build so diagnostics expose deployed assembly version.
5. Pass source SHA as deployment metadata environment values, not as a container tag suffix.
6. Use manifest callbacks only for metadata that is not already covered by Aspire resource annotations.

Keep infrastructure container tags and digest pins independent from app release tags.
