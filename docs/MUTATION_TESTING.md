# Mutation Testing

This document records how ViajantesTurismo uses mutation testing with `Stryker.NET`.

## Test stack

The repository standardizes on:

- xUnit v3
- Microsoft.Testing.Platform (MTP)
- `.NET 11` with `global.json` test-runner configuration:
    - `"test": { "runner": "Microsoft.Testing.Platform" }`
- `xunit.v3.mtp-v2` across test projects via central package management

## Decision

Mutation testing is **adopted** for the configured targets, by owner decision, while the
Stryker.NET MTP runner is still a preview upstream. The `Mutation Testing` workflow
(`.github/workflows/mutation-testing.yml`) calls SharedKernel's `mutation-reusable.yml`, which runs
`dotnet ci run-mutation-tests`, weekly and on manual dispatch. A run is too long for a pull request, so the workflow is a
required check of none: a target whose score is below its `thresholds.break` fails the scheduled run, and that failure is
the signal. Run one target locally while working on its tests.

What the preview status means in practice:

- Treat a surprising result as a possible tool fault first: re-run the target once, and follow the triage workflow
  below before changing code.
- A Stryker.NET update can move scores without any change to the tests. Measure the targets again in the same change
  that moves `mutation.strykerVersion`, and set the floors from that measurement.
- Stryker's bundled compiler can skip a source generator that targets a newer Roslyn version than it carries
  (`ReferencesNewerCompiler`). Mutants in code that depends on such a generator then show as compile errors and do not
  count toward the score.

## Targets and floors

- configs: the `mutation.configFiles` of `.config/sharedkernel-ci.json`, run in order
- Stryker.NET version: `mutation.strykerVersion` (`5.2.0`), installed on first use under
  `TestResults/tools/dotnet-stryker/<version>` and kept out of the tool manifest
- runner: `mtp`
- command: `dotnet ci run-mutation-tests`

The three targets together take under four minutes:

| Config | `thresholds.break` |
| --- | --- |
| Catalog domain (`tests/ViajantesTurismo.Catalog.Application.Tests.Unit/stryker-domain-config.json`) | 95 |
| Catalog application (`tests/ViajantesTurismo.Catalog.Application.Tests.Unit/stryker-application-config.json`) | 85 |
| Admin application (`tests/ViajantesTurismo.Admin.Application.Tests.Unit/stryker-application-config.json`) | 90 |

Every floor is at or above the aim of this document (at least 80 percent, 90 for domain code) and just below the
target's measured score. The Catalog application target mutates four files and only about 18 of its mutants are in
scope, so one more survivor moves its score by about five points.

Mutants reported as compile errors do not count toward the score. They are ordinary invalid mutants, such as a removed
block that leaves a method without a return value, a removed initializer of a required member, or `Count()` replaced by
`Sum()`. Check the report for `ReferencesNewerCompiler` before trusting a compile-error count.

Run all configured targets from the repository root:

```bash
dotnet ci run-mutation-tests
```

The command stops at the first failing config and prints each config's output when its run ends.
Stryker writes its `StrykerOutput` reports next to each config file.

Constraints for adding a target:

- prefer contained unit-test projects first
- prefer projects that reference fewer other projects before higher-level test projects
- keep tested logic in the lowest layer where the behavior belongs
- do not change repository-wide test runner settings

## Mutation result triage workflow

Use this workflow for every mutation finding. Do not add tests for every survivor mechanically.

1. Confirm the run is trustworthy.
   - Use `test-runner: mtp` for this repository's xUnit v3 + MTP stack.
   - Check that the killed mutants name many distinct tests in `killedBy` of the JSON report. When
     every kill names the same test id, the score does not measure the tests.
   - Re-run a failing or surprising target once before changing code.
   - Stop and record tool risk when discovery, timeout, or mapping output is inconsistent.
2. Classify each finding.
   - **Killed**: no action.
   - **Survived**: inspect whether the changed behavior is observable and valuable.
   - **No coverage**: add direct tests only when the target code owns behavior that should be covered.
   - **Timeout**: first check test determinism, infinite loops, and expensive setup before adding ignores.
   - **Equivalent**: document why no externally visible behavior changed.
3. Choose the lowest-value-safe action.
   - Improve an existing direct test when it already owns the behavior.
   - Add a new direct test when there is no focused owner.
   - Delete or rewrite brittle tests when they only mirror implementation details.
   - Ignore only equivalent, generated, tool-bug, or intentionally unobservable mutations.
4. Keep ignores narrow.
   - Prefer a specific mutator, member, or generated-file pattern over a project-wide ignore.
   - Every ignore needs a short reason near the configuration.
   - Revisit ignores when Stryker.NET or the affected production code changes.

High-value tests from mutation findings should assert business-visible outcomes, contract shape,
state transitions, error behavior, or externally observable side effects. Low-value tests usually
mirror private implementation branches, assert incidental ordering, require excessive setup, or
become flaky without improving mutation signal.

## Mutants that stay alive

These mutants stay alive because no observable behavior differs. None is excluded in a Stryker config. The Admin
application rows cover every survivor of that target with `dotnet-stryker` 5.2.0; the Catalog domain row was recorded
with 5.0.0, and the other Catalog survivors are not triaged yet.

| Config | Location | Mutation | Why it stays alive |
| --- | --- | --- | --- |
| Catalog domain | `CatalogTour.ApplyEvent` null check | Statement removed | `CatalogTour` is sealed and `ApplyEvent` is protected, so only the event-sourced aggregate base class calls it, and the base class rejects a null event first. Without the check a null event would reach the `default` arm. |
| Admin application | `CustomerImportCommandHandler.ApplyOverwrite` failure branch | Statement and message removed | `Customer.Revise` runs the same validation as `Customer.Create`. The incoming customer was created from the same row with the same business date, so the revision cannot fail. The branch guards that invariant and throws instead of ignoring a failed `Result`. |
| Admin application | `PaymentAccountMappings.Map(PixKeyTypeDto)` default arm | Message removed | `ToRecipient`, the only caller, rejects every undefined `PixKeyTypeDto` with `Enum.IsDefined` before it maps. The default arm exists for the exhaustive `switch`. |
| Admin application | `CustomerImportConflictDetector` and `CustomerImportDecisions` document null checks | Statement removed | The next call, `DuplicateDetector`, rejects the same argument with the same exception and parameter name. |
| Admin application | Sanitizer result checks in `CustomerImportConflictDetector` and `CustomerImportDecisions` | `&&` changed to `\|\|` | For a non-null input the sanitizer succeeds exactly when its output is not null. |
| Admin application | `CustomerImportWorkflowService.GetValidationFieldAndMessage` | `First()` changed to `FirstOrDefault()` | The preceding pattern already requires at least one validation error. |
| Admin application | `CustomerImportWorkflowService` command content | Empty string replaced | The command carries the parsed document, so the content is never read. |
| Admin application | `CsvDocument` parse options | `SkipBlankLines` inverted | An existing blank-line test covers the behavior. The likely cause is that Stryker does not switch a static initializer at run time; this is not confirmed. |

Rules for the code around these:

- Remove a check that another layer already guarantees instead of adding a Stryker disable comment.
- Keep a check that turns a broken invariant into an exception when ignoring the failure would lose data.
- A `Result` failure always carries its `ErrorDetails`, and validation messages are never empty, so code that
  reads them does not need a fallback value.

## Rollout order and thresholds

Roll out mutation testing from the lowest dependency layer upward:

1. Pure SharedKernel libraries and analyzers/source generators with contained test projects.
2. Domain and application unit tests.
3. Contract tests for published artifacts.
4. Infrastructure and API integration tests only after local targets are stable.
5. Browser/system tests only by explicit exception; mutation testing is usually poor value there.

Every Stryker config sets `thresholds.break` at or just below its measured score, so a score under the floor fails
`run-mutation-tests` locally and in CI. The aim for each target is at least 80 percent. Prefer target-specific
baselines:

- 100 percent is reasonable for small deterministic value objects, analyzers, parsers, and pure
  mapping logic when survivors represent real missed behavior.
- Lower documented minimums are acceptable for integration adapters, generated glue, defensive
  framework paths, and code where equivalent mutations are common.
- Repository-wide line or mutation thresholds are not a substitute for direct ownership by the
  project that owns the behavior.

## Revisit conditions

Revisit the gate when a Stryker.NET update makes scores unstable between runs of the same code, or when upstream
documents stable xUnit v3 + MTP support, which removes the preview caveats above.

## References

- `docs/TEST_GUIDELINES.md`
- `global.json`
- `Directory.Packages.props`
- <https://stryker-mutator.io/docs/stryker-net/configuration/>
- <https://stryker-mutator.io/blog/stryker-net-mtp-runner/>
- <https://xunit.net/docs/getting-started/v3/microsoft-testing-platform>
