# Test Guidelines

This document outlines the testing standards and best practices for the ViajantesTurismo project.

## Testing Strategy

Our strategy follows a test pyramid approach:

- **Unit Tests** (fast, in-memory) — Majority of tests
- **UI Integration Tests** (hosted UI layer, no full browser workflow focus) — Key web composition and route scenarios
- **Contract Tests** (published boundary artifacts) — Stable compatibility checks for external consumers
- **Integration Tests** (database, HTTP) — Key API scenarios
- **Behaviour Tests** (BDD/Gherkin) — Business-critical scenarios
- **System Tests** (Playwright) — Thin layer of critical user journeys through the real UI

**Philosophy:** Fast feedback through comprehensive unit tests, confidence through API and UI integration tests,
business alignment through BDD scenarios, durable boundary confidence through contract tests, and a small deterministic
system-test lane for critical user flows.

## Canonical Admin Test Boundaries

Use `tests/README.md` as the canonical quick-reference matrix for Admin test scopes, host models, and tagging dimensions.

The most important architectural distinction is:

- **open-box test lanes** interact through in-process or fixture-owned seams such as direct type construction,
  Reqnroll contexts, bUnit rendering, or typed API-client seams
- **closed-box test lanes** interact with an externally hosted application surface, such as Playwright against the
  running web app or the Aspire-hosted path proven in this repository

Aspire-hosted testing is the canonical model for full-host Admin test execution.

Contract tests are different from full-host integration tests: they protect a
published boundary artifact that matters to external consumers, such as an
OpenAPI document, a serialized payload shape, or a schema fragment. If the goal
is to prove runtime behavior through persistence and request handling, use
integration tests instead.

API client contracts follow the same boundary rule. Contract-owned API client
interfaces, DTOs, and outcome shapes should be tested with focused seam tests
using fake HTTP handlers or in-memory test servers against the contract-owned
client implementation. Cover the documented response outcomes that callers rely
on, including validation problems and malformed or empty bodies when those are
contract outcomes. Keep app-local fallback behavior in component or app tests,
not in contract client tests. App-level fakes should implement the contract seam
and return documented outcomes; they should not duplicate HTTP parsing. See
[API Client Boundaries](API_CLIENT_BOUNDARIES.md).

## Recommended Tagging Model

When tags or traits are used, keep them orthogonal:

- `Scope` (mandatory, exactly one): unit, behavior, component, contract, ui-integration, integration, system, architecture
- `Host`: in-process, test-server, aspire, browser
- `Focus`: core-behavior, domain-rule, edge-case, regression, security, drift-guard, migration
- `Priority`: smoke, critical
- `Surface`: domain, application, api, web, workflow, solution
- `Area`: bookings, customers, tours, payments, shared
- `Capability`: repository-specific behaviors such as document generation or payment processing

Declare `Scope` with `[TestScope(...)]` (assembly level for a homogeneous project, per class for a mixed one).
`SKTEST018` enforces it. The taxonomy, tie-breaks, and project mapping are in `tests/README.md`.

Use constants instead of hardcoded trait strings when a constant exists:

- shared trait names: `SharedKernel.Testing.TestTraitNames`
- shared cross-project values: `SharedKernel.Testing.TestTraitValues`
- `Area`, `Capability`, and `Surface` values: constants defined once; declare `Scope` with `TestScope`

The [shared constants inventory](CONSTANT_OWNERSHIP.md) maps the app-specific trait values to their test projects.

`SKTEST009` reports `Trait` string literals when a canonical constant can be identified safely.

Trait ownership follows the same boundary rules as production code:

- Neutral trait names belong in shared test support only when multiple test areas use them.
- Neutral trait values belong in shared test support only when multiple bounded contexts use them.
- Admin, Catalog, Public Web, and other area-specific values belong in the owning test project or
  bounded-context test support.
- SharedKernel test helpers must not own Admin- or Catalog-specific values just to reduce local
  strings.

Examples:

- Admin API integration tests can use `Scope=integration`, `Surface=api`, and `Area=bookings`.
- Catalog projection tests can use `Scope=integration`, `Surface=workflow`, and `Area=catalog`.
- Public Web rendering tests can use `Scope=ui-integration`, `Surface=web`, and `Area=public-web`.
- Architecture tests can use `Scope=architecture` and `Surface=solution`.
- SharedKernel tests should use neutral SharedKernel values only when the tested behavior is truly
  reusable across bounded contexts.

Coverage thresholds and reporting should follow [Coverage Ownership](COVERAGE_OWNERSHIP.md), so
transitive coverage from higher-level tests does not replace direct tests owned by the source
project.

## Test Platform: MTP + xUnit v3

This repository uses **xUnit v3** on top of
[**Microsoft.Testing.Platform (MTP)**](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro)

With MTP, each test project compiles into a standalone executable. `dotnet test` orchestrates
discovery and execution but delegates to the test-host process. This means:

- **`dotnet test`** is a thin orchestrator — the real options come from xUnit v3 and MTP extensions.
- The legacy **VSTest** switches (`--filter "FullyQualifiedName~..."`, `--logger`, `--settings`, etc.)
  are **not supported** and will silently return zero tests or produce errors.
- Use `--project` or `--solution` (named options, not positional arguments) to specify what to run.

| Command                                        | Purpose                          |
|------------------------------------------------|----------------------------------|
| `dotnet test --solution ViajantesTurismo.slnx` | Run all tests in the solution    |
| `dotnet test --project <path-to-.csproj>`      | Run tests in a single project    |
| `dotnet test --project <path> -- <args>`       | Pass extra args to the test host |

### Dependency-heavy validation cost

Dependency-heavy tests pay a large fixed startup and readiness cost. Examples include tests that
start application hosts, containers, databases, browsers, queues, or other real infrastructure.
Humans and agents should avoid repeated focused runs of these projects after each small edit.
Prefer one bundled validation pass after a coherent change set, then use focused reruns only to
diagnose a specific failure or confirm a small fix for that failure.

Unit, contract, component, and architecture tests remain good candidates for focused inner-loop
validation when they do not start external dependencies or hosted application resources.

CI follows the same boundary: the `Fast Validation` slice must stay no-host and no-container.
Tests that start Aspire, PostgreSQL, Playwright, browsers, or other real dependencies belong in a
dependency-heavy slice even when the test count is small. Splitting dependency-heavy tests into more
jobs is only a win when measurements show the parallel wall-clock gain is larger than duplicated
restore, build, AppHost, container, database, or browser startup. Otherwise prefer one bundled lane
or shared project fixtures that pay the dependency startup cost once.
Follow the [assembly fixture guidance](../tests/ASSEMBLY_FIXTURE_GUIDANCE.md) when sharing a provider
server; keep mutable state and GUID-owned databases isolated per test.

`ViajantesTurismo.AppHost.Tests` starts each container the first time a selected test needs it, so a focused run pays only for
the services its tests use (see the [README](../tests/ViajantesTurismo.AppHost.Tests/README.md#demand-driven-infrastructure)).

Current external guidance behind this policy:

- GitHub Actions dependency caching improves restore time, but caches are branch-scoped and must not
  contain secrets.
- `actions/setup-dotnet` NuGet caching uses committed lock files and `NUGET_PACKAGES`; it does not
  remove application-host, container, database, or browser startup cost.
- Microsoft.Testing.Platform is a lightweight CI runner, but each test project is still its own test
  module and project-level fixtures remain the right place to share expensive dependency lifetimes.
- Aspire testing is closed-box integration testing: it launches the AppHost and resources as separate
  processes. Use `WebApplicationFactory<T>` for isolated in-process API/component tests instead of
  promoting them to Aspire-hosted tests.

See [Slice membership](ci/main-workflow.md#slice-membership) before adding or moving test projects between CI lanes.

Example — run system tests in headed mode (needs a display; `$env:HEADED = "1"` in PowerShell):

```bash
HEADED=1 dotnet test --project tests/ViajantesTurismo.AppHost.Tests/ViajantesTurismo.AppHost.Tests.csproj
```

`HEADED=1` is the only supported switch under Microsoft.Testing.Platform. The `Playwright.LaunchOptions.*` run-settings
keys are read through the VSTest `ISettingsProvider` of `Microsoft.Playwright.TestAdapter`, which an xUnit v3 MTP host does
not load (the test host has no `--settings` option, and `dotnet test` ignores the unknown `-- Playwright...=...` token
without applying it). `SlowMo` therefore has no switch; override `LaunchOptionsAsync` in a test base class for a local
debugging session.

Official references:

- [GitHub Actions dependency caching](https://docs.github.com/actions/writing-workflows/choosing-what-your-workflow-does/caching-dependencies-to-speed-up-workflows)
- [actions/setup-dotnet NuGet caching](https://github.com/actions/setup-dotnet#caching-nuget-packages)
- [dotnet test with MTP](https://learn.microsoft.com/dotnet/core/tools/dotnet-test-mtp)
- [MTP overview](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro)
- [Aspire testing overview](https://learn.microsoft.com/dotnet/aspire/testing/overview)
- [xUnit v3 on MTP](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform)

Mutation-testing note:

- See [Mutation Testing](MUTATION_TESTING.md) for the targets, their measured scores and floors, and the triage
  workflow for survived, no-coverage, timeout, and equivalent mutations.
- The `Mutation Testing` workflow gates the configured targets in CI. Run them from the repository root:

```bash
dotnet ci run-mutation-tests
```

A target fails when its score is below its `thresholds.break`. The Stryker.NET MTP runner is a preview upstream, so
re-run a surprising result once before changing code.

### Code Coverage with MTP + xUnit v3

This repository uses `coverlet.MTP` for xUnit v3 test projects on Microsoft.Testing.Platform.

#### Canonical commands

Generate fresh Cobertura coverage for every test project, then merge it into an HTML report:

```bash
dotnet ci select
dotnet ci run --coverage
dotnet tool run reportgenerator "-reports:TestResults/selection/execution/results/**/*.cobertura*.xml" \
    "-targetdir:TestResults/CoverageReport" "-reporttypes:Html;Cobertura"
```

Open `TestResults/CoverageReport/index.html` to inspect the aggregated report. `select` without
`--base` selects every test project; `run` without `--slice` runs every slice of the selection
together. Pass `--slice <name>` to collect one CI slice.

#### Important MTP behavior

`run --coverage` deletes the previous results of its execution directory and writes one Cobertura
report per test project under `TestResults/selection/execution/results/<Project>/<tfm>_<rid>/`, and it
fails when a selected test project produced no report. Do not reuse stale results or share an output
filename between parallel test projects.

`tests/testconfig.json` controls Coverlet collection. Async and iterator implementations remain
included. Separate AppHost child processes are not automatically covered; see
[quality gates](ci/quality-gates.md) for the changed-source evidence policy.

### Filtering Tests MTP

xUnit v3 on MTP uses its own filter switches. The following **do NOT work** and will return
zero tests or an error:

- `--filter "FullyQualifiedName~..."` (VSTest syntax)
- `--treenode-filter` (MSTest-only MTP extension)

With **.NET 10+** (this repo), xUnit filter switches go **directly on `dotnet test`** as extra
args — no `--` separator needed.
With .NET 8/9, they must be passed after `--` (e.g. `dotnet test -- --filter-class ClassName`).

See [xUnit v3 MTP docs](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform) for full reference.

#### xUnit v3 filter switches

| Switch                   | Purpose                                           | Example                                                                    |
| ------------------------ | ------------------------------------------------- | -------------------------------------------------------------------------- |
| `--filter-method`        | Run a given test method (wildcards `*` supported) | `--filter-method "*BookingApi*"`                                           |
| `--filter-not-method`    | Exclude a method                                  | `--filter-not-method "SlowTest"`                                           |
| `--filter-class`         | Run all tests in a class (fully-qualified name)   | `--filter-class "Namespace.TourCreationTests"`                             |
| `--filter-not-class`     | Exclude a class                                   | `--filter-not-class "SlowTests"`                                           |
| `--filter-namespace`     | Run all tests in a namespace                      | `--filter-namespace "ViajantesTurismo.Admin.Application.Tests.Unit.Tours"` |
| `--filter-not-namespace` | Exclude a namespace                               | `--filter-not-namespace "ViajantesTurismo.AppHost.Tests.Admin.System"`     |
| `--filter-trait`         | Run tests matching a trait, such as a seam        | `--filter-trait "Scope=unit"`                                              |
| `--filter-not-trait`     | Exclude tests with a trait                        | `--filter-not-trait "Scope=system"`                                        |

> **Seams:** select a lane by seam with `--filter-trait "Scope=<value>"` (see `tests/README.md`) instead of by project,
> folder, or namespace name.
>
> **Multiple values:** pass several quoted values to one switch instead of repeating it:
> `--filter-class "Ns.Tests.FooTests" "Ns.Tests.BarTests"` runs both classes.

```powershell
# Run a single test method (wildcards supported)
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests.Unit --filter-method "*TourCreation*"

# Run all tests in a specific class (fully-qualified name)
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests.Unit --filter-class "ViajantesTurismo.Admin.Application.Tests.Unit.Tours.TourCreationTests"

# Run multiple test classes at once
dotnet test --project tests/ViajantesTurismo.AppHost.Tests --filter-class "ViajantesTurismo.AppHost.Tests.Admin.System.Bookings.ConditionalStateTests" "ViajantesTurismo.AppHost.Tests.Admin.System.Bookings.BookingDeleteAndDialogTests"

# Run all tests in a namespace
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests.Unit --filter-namespace "ViajantesTurismo.Admin.Application.Tests.Unit.Tours"

# Exclude browser-driven system tests by seam
dotnet test --project tests/ViajantesTurismo.AppHost.Tests --filter-not-trait "Scope=system"
```

#### Useful MTP platform options

These are built-in MTP options available on all test projects:

| Option                         | Purpose                                                |
|--------------------------------|--------------------------------------------------------|
| `--list-tests`                 | List discovered tests without running them             |
| `--timeout <value>[h\|m\|s]`   | Global test execution timeout (e.g. `--timeout 5m`)    |
| `--minimum-expected-tests <N>` | Fail if fewer than N tests run (default: 1)            |
| `--maximum-failed-tests <N>`   | Stop after N failures                                  |
| `--help`                       | Show all available options including extension options |
| `--info`                       | Show registered extensions and their options           |
| `--diagnostic`                 | Enable diagnostic trace logging to file                |

```powershell
# List all tests in a project without executing them
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests.Unit --list-tests

# Run with a 10-minute timeout
dotnet test --project tests/ViajantesTurismo.AppHost.Tests --timeout 10m

# See all available options (including xUnit and extension switches)
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests.Unit --help
```

## Test Project Structure

Use [tests/README.md](../tests/README.md) as the canonical project taxonomy and boundary
matrix. Keep this file focused on testing practices, examples, and command details.

## Naming Conventions

### Unit and Integration Tests

**Pattern:** descriptive natural-language phrase with underscores

Use underscores to separate all words for improved readability. Do not append fixed
suffixes like `Expected_Behavior`.

```csharp
// Good
public void Maps_currency_values_for_the_response_model()
public void Creates_a_tour_when_the_request_is_valid()

// Bad
public void Currency_ShouldBeValid()  // Inconsistent
public void TestCreateTour()  // Not descriptive
```

### Feature Files

**Pattern:** `<aggregate>-<capability>.feature`

```text
tour-creation.feature
booking-capacity-management.feature
payment-recording.feature
```

### Behaviour Test Step Definitions

Follow Gherkin/Reqnroll conventions with descriptive method names:

```csharp
[Given(@"a tour exists with minimum (.*) and maximum (.*) customers")]
public void Given_A_Tour_Exists_With_Minimum_And_Maximum_Customers(int min, int max)
```

## Test Structure (AAA Pattern)

Follow the **Arrange-Act-Assert** pattern with explicit comments:

```csharp
[Fact]
public void Invalid_Amount_Should_Return_Invalid_Result()
{
    // Arrange
    const decimal invalidAmount = 0m;

    // Act
    var result = PaymentErrors.InvalidAmount(invalidAmount);

    // Assert
    result.IsSuccess.ShouldBeFalse();
    result.ErrorDetails.Detail.ShouldContain("Payment amount must be greater than zero");
}
```

Benefits: Standard pattern, clear flow, helps identify tests doing too much.

### Assertion readability

Use the repository-owned assertion package across maintained tests:
`SharedKernel.Testing.Assertions`. Wrapper-first is
the policy for maintained test code. If a test project does not already reference the package,
add the project reference and a global `<Using Include="SharedKernel.Testing.Assertions" />`
(or a file `using`) rather than adding direct `Xunit.Assert` calls. `SKTEST006` reports direct
`Xunit.Assert` calls, which are not permitted in test code.

Use extension-style wrapper APIs when they exist, such as `actual.ShouldBe(expected)`,
`actual.ShouldNotBeNull()`, `items.ShouldContain(expected)`,
`text.ShouldContain(expected, StringComparison.Ordinal)`, and
`action.ShouldThrow<InvalidOperationException>()`. Use `Should*` assertion extensions exclusively.
The sole `Xunit.Assert` implementation boundary is the `PandaBear.SharedKernel.Testing.Assertions` package
(`src/SharedKernel/SharedKernel.Testing.Assertions` in the PandaBear.SharedKernel repository),
where wrappers delegate to xUnit. Add new extension wrappers only for assertion patterns with repeated
callers; do not introduce an external fluent assertion package.

Keep method calls and computed values out of assertion arguments when practical.
Assign them to local variables first so failures are easier to inspect while debugging.

```csharp
// Good
var errorType = span.GetTagItem("error.type");
errorType.ShouldBe("InvalidOperationException");

// Avoid
span.GetTagItem("error.type").ShouldBe("InvalidOperationException");
```

Do not call `Should*` on a parenthesized expression such as `(status is "OPEN" or "CLOSED").ShouldBeTrue()`; it hides
the assertion target behind a boolean. Use a semantic assertion such as `status.ShouldBeOneOf("OPEN", "CLOSED")`, or
assign the target to a named local first. `SKTEST013` reports the parenthesized form and offers no code fix, because
choosing the assertion needs the test's intent. Add a new semantic assertion only for a shape with repeated callers.

## Blazor Component Testing (bUnit)

For web projects that use Razor components, bUnit is an appropriate lower-cost UI test tool for components without complex JS interop.

### Test Class Pattern

```csharp
public sealed class BookingStatusBadgeTests : BunitContext
{
    [Theory]
    [InlineData(BookingStatusDto.Pending, "bg-warning")]
    [InlineData(BookingStatusDto.Confirmed, "bg-success")]
    public void Booking_Status_Badge_Should_Apply_Correct_Css_Class_For_Each_Status(
        BookingStatusDto status,
        string expectedCssClass)
    {
        // Act
        var cut = Render<BookingStatusBadge>(parameters => parameters
            .Add(p => p.Status, status));

        // Assert
        var badge = cut.Find("span.badge");
        badge.ClassList.ShouldContain(expectedCssClass);
    }
}
```

### Key Principles

- **Inherit from `BunitContext`** - Provides `Render<T>()` method and test context
- **Use `Render<T>()`** - Renders component with parameters
- **CSS Selectors** - Use `cut.Find()` to query rendered elements
- **ClassList Assertions** - Check individual CSS classes, not combined strings
- **No explicit Arrange** - Component rendering is the arrangement in bUnit tests, so a bUnit render test may omit the
  `// Arrange` comment and keep `// Act` and `// Assert` (the exception is stated in `tests/AGENTS.md`)
- **Semantic Comparison** - Use `cut.MarkupMatches()` for HTML comparison
- **Waits without a timeout** - `ComponentWaits` sets one limit for every wait. Do not pass a shorter one: the first render of
  a state is compiled during the wait, which takes seconds on a busy machine. A wait ends as soon as its condition holds.

See the relevant web test project's README for stack-specific examples and patterns.

## Test Patterns

### Theory Tests

Use `[Theory]` with `[InlineData]` for multiple inputs:

```csharp
[Theory]
[InlineData("BRL", "R$")]
[InlineData("EUR", "€")]
public void Presents_the_symbol_of_every_supported_currency_code(string code, string expected)
{
    var result = CurrencyFormatter.GetSymbol(code);
    result.ShouldBe(expected);
}
```

### Enum Coverage Tests

Ensure all enum values are handled:

```csharp
[Fact]
public void Every_tour_currency_has_a_symbol()
{
    foreach (var code in CurrencyFormatter.TourCurrencies)
    {
        CurrencyFormatter.GetSymbol(code).ShouldNotBe("¤");
    }
}
```

### Error Handling Tests

Always test error conditions:

```csharp
[Fact]
public async Task Creating_a_tour_with_an_unsupported_currency_code_reports_a_currency_error()
{
    var result = await handler.Handle(CreateCommand("JPY"), CancellationToken.None);
    result.IsFailure.ShouldBeTrue();
    result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["currency"]);
}
```

## Test Data & Fixtures

### Approach by Test Type

- **Unit Tests:** Direct instantiation with factory methods (e.g., `Tour.Create()`)
- **Integration Tests:** Fixture-owned HTTP entrypoints with test-owned data
- **Behaviour Tests:** Context objects to share state between steps
- **System Tests:** Playwright plus deterministic helper/page abstractions and fixture-created, test-owned HTTP clients

### Best Practices

- **Prefer object mothers/builders** for complex aggregates and value objects
- **Keep test data in code** (avoid external files unless absolutely necessary)
- **Avoid shared mutable state** between tests
- **Use fixture-created, test-owned ephemeral resources** for integration and system tests instead of exposing raw
  container or DI plumbing to test bodies
- **Use FakeTimeProvider** instead of `DateTime.UtcNow` for deterministic time-based tests

**Example Object Mother:**

```csharp
public static class TestHelpers
{
    public static Customer CreateTestCustomerWithNames(
        string firstName = "John",
        string lastName = "Doe",
        DateOnly? birthDate = null)
    {
        return Customer.Create(
            firstName,
            lastName,
            birthDate ?? new DateOnly(1990, 1, 1),
            "john.doe@example.com",
            "+1234567890",
            /* ... */).Value;
    }
}
```

## Assertions Best Practices

- Use specific wrapper assertions (`ShouldBe`, `ShouldContain`) over generic `ShouldBeTrue`
- Multiple related assertions in one test are acceptable
- Avoid conditional logic in assertions
- Be specific but not fragile (e.g. check that the message contains key phrase, not exact text)

## Testing Best Practices

## Parallel-Safe Test Design

Parallel execution is the default expectation for most tests in this repository.
Use these rules to avoid flaky behaviour:

- **Own your data per test**: create tours/customers/bookings inside the test (or via helper methods)
  instead of relying on shared seeded rows.
- **Use stable identifiers**: prefer ID-based navigation and selectors (`/tours/{id}`, `/bookings/{id}`)
  over non-unique text filters (first name, title text only).
- **All assertions must be deterministic**: assert against a known entity, route, unique identifier,
  or stable semantic locator rather than whichever row happens to be visible.
- **Avoid first-page assumptions** in paginated lists: if list presence is asserted, constrain the dataset
  or UI state first (for example, by explicit sort/filter/search) rather than assuming row visibility on page 1.
- **Do not depend on default unsorted order** from data grids or backend queries.
- **Separate concerns**: route/title checks should not depend on list ordering assertions.
- **Use serial collections only when required** (exact-count assertions, destructive DB resets,
  or scenarios that intentionally mutate the shared baseline state).
- **Document intentional exceptions**: if a test remains serial, seeded, or exact-dataset dependent on purpose,
  record why it remains and what would allow it to be rewritten.
- **Do not scan paginated lists for non-pagination behaviour**: if the scenario is not about paging,
  navigate directly by known ID/route or use deterministic owned-data row targeting.
- **Use `AspireTestApplication` for concurrent AppHosts**: it keeps DCP resource names suffixed and
  preserves Aspire testing defaults that disable the dashboard and randomize resource ports.

Antipatterns to avoid:

- `table tbody tr`.First
- text-only row matching when multiple rows could qualify
- iterating paginator buttons until an item is eventually found
- assertions that only pass because the item happened to land on page 1
- pagination traversal helpers that click through pages until a matching row eventually appears

### Parallel-safe telemetry tests

`ActivityListener` is process-global. A listener that matches only `ActivitySource.Name` can capture activities from
another parallel test that creates a distinct source with the same stable production name.

- Prefer a test-owned, injected `ActivitySource` and match the exact instance with `ReferenceEquals`.
- Keep the listener and source scoped to one test and dispose both after all instrumented work completes.
- Capture stopped activities, when tags and status are complete, rather than started activities.
- Use thread-safe capture storage when callbacks can overlap.
- When the production source is static and cannot be injected, give the operation a test-owned parent
  `ActivityContext` and filter assertions by its trace and parent-span identifiers.
- A per-test OpenTelemetry provider with an in-memory exporter is appropriate for exporter-pipeline tests. Use a
  unique source name when the test owns the source.
- Reference matching does not isolate tests that intentionally share the same source instance. Retain trace
  correlation or a narrowly justified serial collection for those genuinely global instrumentation tests.
- Do not add a shared process-wide listener fixture or assume listener disposal cancels callbacks already in flight.

### System-test-specific base class guidance

- Use `AspireSystemTestBase<TFixture>` for tests that can safely run in parallel with owned data.
- The Admin system-test project currently has no serial base or serial test classes. Prefer owned-data tests rather
  than introducing destructive baseline resets.

### Intentional serial exception patterns

Serial execution should remain the exception, not the default.
When a test stays serial on purpose, it should be both thin and clearly justified.

In this repository, the acceptable survivor patterns are:

- **destructive-reset browser smokes** when the UI must be verified after a true
  database clear/reset rather than component-only rendering
- **explicit empty-list API contract smokes** when a real empty database response
  must be verified for status code and array contract shape

The current Admin integration and system-test projects have no serial survivors.

If a test does not fit one of those patterns, prefer rewriting it to owned-data
parallel execution before accepting a serial exception.

If a test intermittently fails only in full-suite runs but passes alone, treat it as a parallel-safety smell and
apply the rules above before increasing timeouts.

### FIRST Principles

- **Fast**: Unit tests < 100 ms, Integration ~24 s (includes database setup), Behaviour < 10s (frontend system tests when
  added will be slower)
- **Independent**: Tests run in any order without a shared state
- **Repeatable**: Same result every time (use `FakeTimeProvider` instead of `DateTime.UtcNow`)
- **Self-Validating**: Clear pass/fail without manual inspection
- **Timely**: Written with production code

### Guidelines

- One logical assertion per test (test one behaviour)
- Test public behaviour, not implementation details
- Extract common setup to helper methods (e.g., `TestHelpers.CreateTestCustomerWithNames()`)
- Before implementing multistep logic that is not the core behaviour under test,
  look for an existing helper method or helper class first.
- If no suitable helper exists and the logic is repeated or hurts readability,
  prefer creating a helper and then using it instead of inlining the plumbing.
- Extract shared helpers only for genuinely duplicated mechanics.
- Do not declare helper methods, nested helper types, or local functions in xUnit test classes, whatever their
  accessibility. Keep one-off setup and assertions inline in the test body, and move reusable setup, assertions,
  fakes, and builders to a helper type in its own file near the tests. `SKTEST004` enforces this.
- Keep the behaviour under test and assertions visible in the test body;
  move only non-test-critical setup, navigation, and mechanical steps into helpers.
- Avoid narration-style comments when a simple Arrange / Act / Assert structure or a small helper method
  makes the intent clear.
- Avoid conditional logic in test bodies unless the conditional behaviour itself is what the test is proving.
- Avoid `Thread.Sleep()` and unnecessary waits
- No test execution order dependencies

### System-test selector strategy

Prefer selectors in this order:

1. **Accessible semantic selectors**
   - role + accessible name
   - label-based field lookup
   - heading/link/button names
2. **Business-key selectors**
   - known `href`
   - known entity ID in the route
   - unique identifier text owned by the test
3. **Explicit test hooks** only when semantic and business-key selectors are insufficient

Avoid introducing raw HTML IDs or brittle CSS traversal solely to compensate for weak test setup.

### Blazor Server interactivity and browser readiness

`ViajantesTurismo.Management.Web` owns its render-mode policy in `Components/App.razor`.
`HeadOutlet` and `Routes` use `InteractiveServer`, so route UI is available during prerendering.
`MainLayout` keeps the route subtree inert and `aria-busy` until `RendererInfo.IsInteractive` is
true. This preserves visible SSR content while preventing users and browser tests from acting on
controls before their event handlers are available.

The app root provides a user-visible accessible loading status while the SSR route remains inert and
a no-JavaScript error message when interaction cannot become available.

- Keep this policy at the app root. Do not add route-level render modes, hidden hydration markers,
  JavaScript readiness probes, or test-only readiness UI.
- System tests use `DOMContentLoaded` to complete navigation. The shared base retries a transient
  circuit startup only while the user-visible route layout remains inert; tests then wait for the
  specific heading, form control, link, or state they exercise. Playwright actionability waits
  handle visible and enabled controls; `NetworkIdle` is not a Blazor readiness signal.
- Changes to the render-mode policy must preserve the inert and `aria-busy` contract until
  `RendererInfo.IsInteractive` is true and add focused coverage for that contract.

References: [Blazor render modes](https://learn.microsoft.com/en-us/aspnet/core/blazor/components/render-modes?view=aspnetcore-10.0),
[Blazor lifecycle](https://learn.microsoft.com/en-us/aspnet/core/blazor/components/lifecycle?view=aspnetcore-10.0), and
[Playwright actionability](https://playwright.dev/dotnet/docs/actionability).

## Mapper Testing Pattern

All mapper methods need three tests:

1. **Valid Values** (Theory with InlineData)
2. **Coverage** (Iterate all enum values)
3. **Error Handling** (Invalid value throws ArgumentOutOfRangeException)

## Integration and System Test Host Essentials

### Integration tests

```csharp
[Collection("Api collection")]
public sealed class ToursApiTests : IDisposable
{
    // Assert status codes
    response.StatusCode.ShouldBe(HttpStatusCode.OK);

    // Assert response content
    var tour = await response.Content.ReadFromJsonAsync<GetTourDto>();
    tour.ShouldNotBeNull();

    // Assert database state
    var dbTour = _dbContext.Tours.FirstOrDefault(t => t.Id == tourId);
    dbTour.ShouldNotBeNull();
}
```

In-process API tests pass the public marker type of the API to `WebApplicationFactory<TEntryPoint>`: `ApiMarker` for the
Admin API and `CatalogApiMarker` for the Catalog API. Tests of a web app pass its `App` component. Do not add another entry
point type, a partial `Program` shim, a coverage exclusion, or a suppression only to support the factory.

Integration tests should:

- exercise the API through `HttpClient`
- expose typed contract clients for bookings, customers, and tours as the ideal SUT entrypoints
- use a narrow shared host seam only when multiple hosted fixtures need the same client/base-address contract
- keep database lifecycle operations behind fixture or base-class infrastructure rather than exposing them to test bodies
- avoid direct test-body dependence on `IServiceProvider` or generic scope runners
- prefer Aspire-managed host ownership as the target direction when full application hosting is required

### UI integration tests

UI integration tests should:

- exercise the running web application below full browser system-test workflow depth
- focus on hosted route/page composition and application wiring
- keep the browser-system entrypoint separate from non-browser setup/reset support seams
- avoid drifting into either raw component tests or full user-journey system coverage

### System tests

System tests should:

- exercise the system through Playwright and visible business behavior
- treat the browser-visible web entrypoint as the SUT seam
- use fixture-created, test-owned clients for deterministic API setup; keep reset work behind fixture and base-class
  infrastructure, using a shared hosted contract only when it is genuinely useful
- navigate by deterministic IDs, routes, and semantic selectors
- keep application-host details behind Aspire-backed fixtures, page objects, and workflow helpers
- treat direct service access as fixture-internal plumbing, not as a public test seam
- keep full-system browser execution on the Aspire-managed path rather than reintroducing hybrid host plumbing

## Behavior and BDD/Gherkin Patterns

Use [BDD Guide](../tests/BDD_GUIDE.md) as the canonical Reqnroll/Gherkin guide for feature
organization, tags, step definitions, living documentation, and Gherkin linting. Keep behavior tests
declarative and domain-focused; do not turn them into UI or infrastructure tests.

## BDD Coverage & CI

### Coverage Goals

- **Changed executable code:** CI enforces 90% combined line and condition coverage
- **Whole-repository coverage:** trend reporting on full runs
- **Integration Tests:** All API endpoints
- **Behaviour Tests:** Business-critical scenarios

Focus on happy paths, error paths, and boundary conditions. Don't obsess over 100% coverage or testing simple
getters/setters.

### Coverage Configuration

Code coverage uses `coverlet.MTP` with Microsoft.Testing.Platform. Collection settings live in
`tests/testconfig.json`; ReportGenerator produces merged Cobertura and HTML.

```bash
# Collect per-project Cobertura through the CI engine, then aggregate
dotnet ci select
dotnet ci run --coverage
dotnet tool run reportgenerator "-reports:TestResults/selection/execution/results/**/*.cobertura*.xml" \
    "-targetdir:TestResults/CoverageReport" "-reporttypes:Html;Cobertura"
```

See [quality gates](ci/quality-gates.md) for the 90% changed-code policy, evidence validation,
local verification command, and child-process instrumentation limitations.

### CI integration

CI runs split test lanes and coverage collection through GitHub Actions. See
[CI overview](ci/overview.md) for the current workflow and required checks.

### Running Tests

```powershell
# All tests in the solution
dotnet test --solution ViajantesTurismo.slnx

# Single project
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests.Unit/ViajantesTurismo.Admin.Application.Tests.Unit.csproj

# Filter to specific methods (MTP/xUnit v3 syntax — see "Filtering Tests" above)
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests.Unit --filter-method "*Mapper*"

# Run specific test classes
dotnet test --project tests/ViajantesTurismo.AppHost.Tests --filter-class "ViajantesTurismo.AppHost.Tests.Admin.System.Bookings.ConditionalStateTests" "ViajantesTurismo.AppHost.Tests.Admin.System.Bookings.BookingDeleteAndDialogTests"
```

> **Reminder:** Do NOT use `--filter "FullyQualifiedName~..."` — that is VSTest syntax and
> will silently return zero tests under MTP. Use `--filter-class`, `--filter-method`, etc.

### Running Tests with Coverage

```bash
# All tests with Cobertura coverage and an aggregated HTML report
dotnet ci select
dotnet ci run --coverage
dotnet tool run reportgenerator "-reports:TestResults/selection/execution/results/**/*.cobertura*.xml" \
    "-targetdir:TestResults/CoverageReport" "-reporttypes:Html;Cobertura"
```

> If `tests/testconfig.json` changed, recollect coverage before building the HTML report.

See [Code Quality](CODE_QUALITY.md#test-coverage-tools) for full coverage tool configuration and report generation.

## Container DNS Fails Across a Whole Suite (Rootless Podman)

**Symptom.** Aspire-backed tests fail to reach a container by name — SeaweedFS,
a database, an identity provider — and everything downstream of it goes
unhealthy. Containers start, networks exist, `podman ps` looks right, and the
same test passes when run alone. netavark may log `aardvark-dns runs in a
different netns`.

**Mechanism.** Rootless Podman gives every container one shared network
namespace, reference counted at
`$XDG_RUNTIME_DIR/containers/networks/rootless-netns/ref-count`, and runs the
`aardvark-dns` daemon inside it. When the last container exits the namespace is
torn down; the next container creates a fresh one. aardvark-dns is started and
reconfigured only by netavark, and on the update path Podman rewrites the config
file and sends `SIGHUP` **without entering the namespace** — so nothing
re-checks which namespace the daemon is actually in. If a teardown does not
complete, the daemon survives into a namespace that belongs to nothing, and
every container started afterwards is handed a DNS server it cannot reach.

Since netavark 1.10 the condition is detected and logged, and deliberately not
repaired. The upstream reasoning is that a tool cannot know whether other
containers are still using the old namespace, so killing the daemon could break
name resolution for something still running. A separate process-exit race was
fixed in netavark 1.11; it does not provide a
safe general repair for a daemon serving the wrong namespace.

**What is NOT the trigger.** Concurrent container creation on its own does not
cause it. Measured on podman 5.7.0 / netavark 1.16.1 / aardvark-dns 1.16.0: six
workers creating a network, running two containers, resolving a name and tearing
down, for three rounds — 18/18 lookups fine, clean teardown. Repeated with
overlapping lifetimes and `SIGKILL` teardown — 24/24 fine. So do not reach for
serialization first; check the daemon.

**Check and recover.**

```bash
dotnet repo verify-podman-dns
# exits 1 when stale state is detected
```

The hosted-test fixture starts containers on first demand, so a container that cannot become healthy fails only the tests
that need it, with an error that names it. Run the preflight before the run.

The preflight supports only local rootless Podman and fails closed for remote
services. It is intentionally check-only. Podman does not expose a lock that
lets an external process prove no container can start during a repair, so an
automatic kill or config deletion would race container startup.

Recovery is an explicit maintenance action. Stop all rootless containers and
ensure no other Podman operation can start. Do not trust `aardvark.pid` alone:
it may be missing, stale, or point to a reused PID. Recovery tooling must first
open a Linux pidfd for each candidate PID in the preflight diagnostic. While
that identity-stable handle remains open, revalidate that the process belongs
to the current user, `/proc/<pid>/comm` is exactly `aardvark-dns`, and its
NUL-delimited command line contains an exact `--config` argument for the
`aardvark-dns` directory under the run root reported by `podman info`. Signal
only through that same pidfd. Abort on any missing, changed, or ambiguous
evidence. If no reviewed pidfd-aware recovery tool is available, restart the
rootless user session or host instead of signalling a bare PID.

After stopping every validated daemon, verify it exited and remove only that
exact run root's aardvark configuration directory. Do not use a global `pkill`,
a guessed path, `kill <pid>`, or a PID copied from the stale file. aardvark-dns
restarts with the next container. See the upstream
[wrong-namespace detection and recovery rationale](https://github.com/containers/netavark/commit/5a0031a36701492c8ab6f22343e909a21a233aaa)
and the separate [process-exit race fix](https://github.com/containers/netavark/commit/e18defc3897fee03426405a5255ac9f7c5dcb20c).

Run the check before a full-suite run. If it reports healthy and DNS still
fails, the fault is elsewhere and serialization is the next thing to try:

```bash
dotnet test --solution ViajantesTurismo.slnx --max-parallel-test-modules 1
```

## Related Documentation

Use the [documentation source-of-truth map](README.md#source-of-truth-map) for related repository guidance.
See the [test helper inventory](testing/TEST_HELPER_INVENTORY.md) before adding or moving a shared test helper.

## Summary

Good tests are **Fast**, **Independent**, **Repeatable**, **Self-Validating**, and **Timely** (FIRST). Follow these
guidelines to maintain a high-quality test suite that gives confidence when making changes.

**Key Principles:**

- Test pyramid: More unit tests, fewer integration tests, minimal system tests
- Use declarative BDD scenarios in domain language
- Prefer object mothers/builders over complex test data
- Tag scenarios to link business requirements with technical implementation
- Keep tests fast, independent, and focused on behaviour

## Common Anti-Patterns to Avoid

❌ Testing too many things in one test
❌ Fragile tests (exact error message matching)
❌ Using `Thread.Sleep()` or arbitrary delays
❌ Tests depending on execution order or shared state
❌ Complex logic in tests (loops, conditionals)
