# CI overview

This folder contains maintainer-facing documentation for the repository's GitHub Actions
validation and governance setup.

## Current model

The repository uses a consolidated main validation workflow in
`.github/workflows/ci.yml` plus separate governance workflows for dependency review,
workflow linting, secret scanning, and supplemental devcontainer validation.

The main CI workflow runs on:

- pull requests targeting `main`
- pushes to `main`
- merge queue checks (`merge_group`)
- a nightly `schedule` (03:17 UTC), which selects every test project
- `workflow_dispatch`

The workflow-level concurrency policy cancels stale runs for non-`main` refs while
preserving in-flight `main` runs. This keeps pull request iteration responsive without
interrupting post-merge validation on the protected branch.

Dependabot version updates cover four ecosystems: GitHub Actions, the .NET SDK pin (all updates ignored), NuGet
packages, and Dev Container Features. See [Governance](governance.md#dependabot-configuration) for the
current schedules and grouping rules.

## Documentation map

- [Dependency/license evidence](dependency-license-evidence.md) — license exceptions, package evidence, complete snapshots, and native provenance

- [Test diagnostics](test-diagnostics.md) — per-attempt failure metadata, privacy, and proposed resource correlation
- [Warning policy](warning-policy.md) — diagnostic classification, enforcement owners, and exception lifecycle
- [Pin update review](pin-update-review.md) — Action/container update coverage and review evidence

- [Main workflow](main-workflow.md) — triggers, jobs, docs-only optimization, and
  workflow evolution
- [Quality gates](quality-gates.md) — build analysis, changed-code coverage, limitations,
  and branch-protection migration
- [Artifacts and local reproduction](artifacts-and-local-reproduction.md) — CI artifacts
  and the local commands used to reproduce failures
- [CI output UX](output-ux.md) — readability and machine-consumability guidance for logs,
  summaries, annotations, and artifacts
- [Governance](governance.md) — action pinning, CODEOWNERS, Dependabot, and branch
  protection
- [Security hardening baseline](security-hardening.md) — CI dependency acquisition,
  checksum expectations, and low-trust execution rules
- [Telemetry and generated guardrails](telemetry-generated-guardrails.md) — generated-output,
  package-consumption, and telemetry contract safety model
- [Trust boundaries](trust-boundaries.md) — fork PR, same-repo branch, and privileged
  automation boundaries
- [Supplemental workflows](supplemental-workflows.md) — dependency review, Actionlint,
  secret scan, and devcontainer smoke

## Required status checks

See [Governance](governance.md#branch-protection-rules) for the required merge-gate checks and
their workflow-job mapping.

## Next required work

The near-term required work is to monitor the new split validation slices in normal use,
review the emitted timing data, improve CI output readability and machine consumability,
and adjust path gates only when measured CI timing or reliability data justifies it.

## Related documentation

- [Contributor CI summary](#contributor-ci-summary) — contributor-facing CI summary
- [Code Quality Tools](../CODE_QUALITY.md) — CI-owned linting and formatting guidance

## Contributor CI summary

This summary moved here from the root README.

Every pull request and push to `main` is validated by GitHub Actions. The main validation workflow
is `.github/workflows/ci.yml`, with additional governance workflows for dependency review, secret
scanning, workflow linting, and supplemental devcontainer checks.

Protected-branch governance also requires verified signed commits for merges to `main`.
This repository documents GPG as the recommended contributor signing path while still
accepting other GitHub-verified signature types. See
[CONTRIBUTING.md](../../CONTRIBUTING.md#signed-commits) and [governance.md](governance.md)
for the workflow details and merge-method constraints.

The required checks on `main` are documented in [governance.md](governance.md).
The main CI test slices preserve their required check names and use lightweight success paths when
path detection shows an expensive slice is not required. The repository-owned `Quality Gate`
aggregates coverage and enforces 90% coverage on changed executable lines and conditions.
See [quality gates](quality-gates.md) for analysis limitations.

To reproduce the core checks locally, run:

```powershell
dotnet build ViajantesTurismo.slnx
dotnet test --solution ViajantesTurismo.slnx
```

For CI internals and maintainer-facing policy, including workflow structure, docs-only
optimizations, artifact behavior, permissions, fork PR handling, branch protection, and
local quality-gate details, see the sections above and the linked pages.
