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
limit needs a path-scoped `.editorconfig` exception that names its owner and the issue that removes it;
`BookingFinancialHistory.Persistence.cs` is the only one today. Lower the threshold as exceptions are
refactored; never raise it.

## Production code metrics

The required Solution Build job measures every tracked C# project under `src/` and `scripts/` after locked restore.
It builds the SharedKernel metrics CLI from the immutable source revision in the workflow. The application owns the
[targets and per-symbol allowances](../../.config/code-metrics/) and [project selection](../../scripts/check-code-metrics.sh).
The complete per-project reports and failing measurements are in the `code-metrics` artifact for seven days.

| Metric | Target | Application policy |
| --- | ---: | --- |
| Cognitive complexity | ≤15 | Gate explicit routines. Nesting costs make this complementary to branch count. |
| Branch complexity | ≤20 | Gate explicit routines. The existing CA1502 analyzer retains its own counting rules and limit. |
| Parameters | ≤7 | Gate explicit routine signatures, including constructors. Review primary constructors manually. |
| Physical routine length | ≤60 | Gate all projects. Review physical length under each project’s `Migrations/` directory with its EF schema changes. |
| Type coupling | ≤30 | Review against project role. HTTP mapping and service registration reference numerous framework and contract types. |
| Shared-state cohesion | ≥0.30 | Review types declaring instance state with at least four eligible methods. Inspect which methods and fields connect each pair. |

Apply a gate to every measured symbol on each build. Older outliers have one allowance per project, framework, symbol and metric.
A new signature or a value beyond its allowance fails. When a change reduces an outlier, lower its recorded value or remove the entry
once it meets the target. Architecture maintainers review increases individually with evidence and the owning team. Keep API compatibility,
validation order and persistence contracts intact when choosing a simplification. Duplication remains a code-review concern.

To reproduce, stage the pinned application candidate, restore the solution in locked mode, and build the metrics tool from the
exact SharedKernel revision in `ci.yml`. From the application root, pass the path to the Release DLL:

```bash
bash scripts/check-code-metrics.sh /path/to/SharedKernel.CodeMetrics.Tool.dll
```

The [production baseline](code-metrics-baseline.md) records the project inventory, measurement gaps, and reasons for the thresholds.

## Formatting

The `Format` job in `ci.yml` runs `dotnet format ViajantesTurismo.slnx --no-restore --verify-no-changes` in
parallel with `Solution Build`, and `Quality Gate` requires it, so no ruleset change is needed. It is a
separate job because Roslyn does not enforce some style rules on build: IDE0001 and IDE0002 are
`EnforceOnBuild.Never`, so the build passes while `dotnet format` reports them. Running it beside the build
keeps the build's critical path unchanged at the cost of a second restore. Reproduce locally with the same
command after `dotnet restore`; fix findings with `dotnet format` or `dotnet format style --diagnostics <ids>`.

## Coverage collection

`coverlet.MTP` 10.1.1 replaces the Microsoft coverage extension and runs with xUnit v3 on
Microsoft.Testing.Platform. The authoritative configuration is `tests/testconfig.json`.
It excludes test assemblies, AppHost, migrations, generated files, and explicitly generated
or excluded attributes. Compiler-generated async and iterator implementations remain included.

Coverage of separate AppHost child processes is not automatically equivalent to the previous
collector. A running end-to-end scenario does not prove that its child-service code was
instrumented. Missing coverage evidence for changed source fails the gate rather than being
silently discarded. Resolve instrumentation or add appropriate direct tests; do not hide gaps
with broader exclusions.

The `Quality Gate` CI job downloads selected test-slice artifacts and runs without secrets,
including on fork pull requests. Failed selection or tests fail the aggregate first. A locked
restore and Release build of the full solution also cover samples and benchmarks outside test
dependency graphs. Each test project writes its Cobertura report into its own `results/<Project>/`
directory. ReportGenerator 5.6.1 merges the reports into HTML for local inspection.

## Changed-code policy

Pull requests and merge groups require at least **90% combined coverage of changed executable
lines and conditions**. This is not a whole-repository 90% threshold. Full runs publish coverage
trends; selected slices do not represent repository-wide trends.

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
`Secret Scan`, plus `PR Metadata`. `Dependency Review` and `PR Metadata` are reported as
`Dependency Review / Review` and `PR Metadata / Validate squash header` after the shared-workflow adoption; the
ruleset update is a manual step to do before that change merges. Strict up-to-date checks, GitHub Actions check attribution (app `15368`), signed commits,
additional review requirements, and the no-bypass policy remain in force. Branch protection and ruleset
`14460324` were read back and verified on October 20, 2026.

Workflow changes do not update remote protection automatically. For any future replacement:

1. Confirm the replacement check passes on the exact pull-request head before changing protection.
2. Read both branch protection and every active ruleset targeting `main`.
3. Replace only the retired status, preserving check attribution and all other protection settings.
4. Read back both settings and confirm the pull request still requires the intended checks.
