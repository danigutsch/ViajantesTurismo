# Quality gates

The repository owns build analysis and coverage checks in source control. No hosted analysis
account, scanner, connected-mode configuration, or analysis token is required.

## Build analysis

The pinned .NET SDK 11.0.101 supplies analyzers with `AnalysisLevel=latest`,
`AnalysisMode=All`, code-style enforcement, and warnings treated as errors.
SharedKernel analyzers, architecture tests, test checks, dependency review, and secret
scanning remain independent gates. `.editorconfig` owns scoped severity policy.

Cyclomatic complexity is limited by `CA1502`: `CodeMetricsConfig.txt` sets the threshold (50) and
`.editorconfig` enables the rule as a warning, so an over-limit method fails the build. A method above the
limit has no path-scoped `.editorconfig` exception today: `CA1502` applies to every project without a
path exception. Refactor the method; never raise the threshold.

## Production code metrics

The `validate / Build` job measures every tracked C# project under `src/` and `scripts/` after locked restore on a full
run, and the affected ones on a selective run.
It builds the SharedKernel metrics CLI from the immutable source revision in the workflow. That revision is a
documented third SharedKernel pin, separate from the package pin and the shared-workflow SHA (see
[Governance](governance.md#dependabot-configuration)); move it deliberately and review the metrics output. The application owns the
[targets and per-symbol allowances](../../.config/code-metrics/) and [project selection](../../scripts/check-code-metrics.sh).
The complete per-project reports and failing measurements are in the `production-code-metrics` artifact.

| Metric | Target | Application policy |
| --- | ---: | --- |
| Cognitive complexity | ≤15 | Gate explicit routines. Nesting costs make this complementary to branch count. |
| Branch complexity | ≤20 | Gate explicit routines. The existing CA1502 analyzer retains its own counting rules and limit. |
| Parameters | ≤7 | Gate explicit routine signatures, including constructors. Review primary constructors manually. |
| Physical routine length | ≤60 | Gate all projects. Review physical length under each project’s `Migrations/` directory with its EF schema changes. |
| Type coupling | ≤30 | Review against project role. HTTP mapping and service registration reference numerous framework and contract types. |
| Shared-state cohesion | ≥0.30 | Review types declaring instance state with at least four eligible methods. Inspect which methods and fields connect each pair. |

Apply a gate to every measured symbol on each build. Each accepted outlier has one allowance per project, framework, symbol and metric.
A new signature or a value beyond its allowance fails. When a change reduces an outlier, lower its recorded value or remove the entry
once it meets the target. Architecture maintainers review increases individually with evidence and the owning team. Keep API compatibility,
validation order and persistence contracts intact when choosing a simplification. Duplication remains a code-review concern.

To reproduce, stage the pinned application candidate, run `dotnet tool restore` and restore the solution in locked mode. From
the application root, run the script, which scans with the pinned `code-metrics` local tool:

```bash
bash scripts/check-code-metrics.sh
```

## Formatting

The `validate / Format` job runs `dotnet format ViajantesTurismo.slnx --no-restore --verify-no-changes` on a full run and
`dotnet ci verify-format` on the affected projects of a selective run, in
parallel with the build, and `Quality Gate` requires it, so it needs no ruleset entry of its own. It is a
separate job because Roslyn does not enforce some style rules on build: IDE0001 and IDE0002 are
`EnforceOnBuild.Never`, so the build passes while `dotnet format` reports them. Running it beside the build
keeps the build's critical path unchanged at the cost of a second restore. Reproduce locally with the same
command after `dotnet restore`; fix findings with `dotnet format` or `dotnet format style --diagnostics <ids>`.

## Coverage collection

`coverlet.MTP` 10.1.1 collects coverage with xUnit v3 on Microsoft.Testing.Platform. The authoritative configuration is `tests/testconfig.json`.
It excludes test assemblies, AppHost, migrations, generated files, and explicitly generated
or excluded attributes. Compiler-generated async and iterator implementations remain included.

Coverage of separate AppHost child processes is not automatic. A running end-to-end scenario does
not prove that its child-service code was instrumented. Missing coverage evidence for changed source fails the gate rather than being
silently discarded. Resolve instrumentation or add appropriate direct tests; do not hide gaps
with broader exclusions.

The `validate / Changed-code coverage` job downloads the evidence of the selected test jobs and runs without secrets,
including on fork pull requests; `Quality Gate` reports it with the tests, the build and formatting.
The build job runs a locked restore of the solution and a Release build: the full solution on a full run, which also covers
benchmarks outside test dependency graphs, and the affected projects on a selective run. Each test project writes its Cobertura report into its own `results/<Project>/`
directory. ReportGenerator 5.6.1 merges the reports into HTML for local inspection.

## Changed-code policy

Pull requests and merge groups require at least **90% combined coverage of changed executable
lines and conditions**. This is not a whole-repository 90% threshold. CI publishes no coverage trend, and
selected slices do not represent repository-wide coverage.

`dotnet ci coverage verify` reads `.config/sharedkernel-ci.json`: `coverage.thresholdPercent` (90),
the `coverage.include` patterns (`src/*.cs`, `src/*.razor`), and the `coverage.exclude` patterns
(migrations, `obj`, generated files, and AppHost). It runs its own zero-context `git diff <base>...HEAD`
with repository Git configuration and attributes neutralized, reads every `*.cobertura*.xml` under each
`--report`, and refuses a report with a document type declaration. A line is covered when a report of a
test project that owns its file hits it; `coverage.ownership` names the owners, as
[Coverage Ownership](../COVERAGE_OWNERSHIP.md#enforcement) describes. A file without a coverage entry is exempt only when the Release portable PDBs that
`coverage record-symbols` recorded name its current content hash and map no executable code to it.
Missing, stale, or executable symbol evidence still fails. This supports interface-only files without
hiding uninstrumented application code. Its JSON output defaults to `TestResults/coverage-gate.json`.

```bash
# Collect coverage for every test project through the CI engine
dotnet tool restore
dotnet ci select
dotnet ci run --coverage

# Build current Release symbols for non-executable source evidence
dotnet restore ViajantesTurismo.slnx --locked-mode
dotnet build ViajantesTurismo.slnx -c Release --no-restore
dotnet ci coverage record-symbols

# Replace the base with the actual comparison base (full object ID) when reproducing a CI run
dotnet ci coverage verify --report TestResults/selection \
  --base "$(git rev-parse origin/main)" --symbols TestResults/symbol-evidence.json
```

Use `--output <path>` to select another JSON evidence path. Inspect the JSON result when the check
fails, and merge the reports with ReportGenerator for an HTML view. Never reuse stale reports after
source, test, collector, or configuration changes.

## Branch protection

The required workflow check is `Quality Gate`, with `Build and Test`, `Lint`, `Dependency Review`, and
`Secret Scan`, plus `PR Metadata`. `Dependency Review`, `Secret Scan`, and `PR Metadata` are reported as
`Dependency Review / Review`, `Secret Scan / Secret scan`, and `PR Metadata / Validate squash header`. Strict up-to-date checks, GitHub
Actions check attribution (app `15368`), signed commits, additional review requirements, and the no-bypass
policy apply through branch protection and ruleset `14460324`.

Workflow changes do not update remote protection automatically. To replace a required check:

1. Confirm the replacement check passes on the exact pull-request head before changing protection.
2. Read both branch protection and every active ruleset targeting `main`.
3. Replace only the retired status, preserving check attribution and all other protection settings.
4. Read back both settings and confirm the pull request still requires the intended checks.
