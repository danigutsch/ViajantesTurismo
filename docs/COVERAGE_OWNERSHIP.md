# Coverage Ownership

This document defines how coverage should be interpreted for repository quality decisions.
See the [project test coverage inventory](testing/PROJECT_TEST_COVERAGE.md) for the expected
acceptance layers and current evidence for each production project.

## Principle

Coverage belongs to the project or assembly that owns the behavior. Transitive coverage from a
higher-level application test can reveal execution paths, but it does not prove that the lower-level
library has focused behavior tests.

Examples:

- `SharedKernel.Mediator` behavior should be covered by mediator tests, not only by application
  code that happens to dispatch through mediator.
- API contract shape should be covered by contract tests, not only by full-host integration tests.
- UI rendering behavior should be covered by the owning web test project, not by unrelated system
  tests that pass through the same page.

## Ownership rules

| Source surface | Direct coverage owner | Notes |
| --- | --- | --- |
| Pure SharedKernel libraries | Matching `SharedKernel.*.Tests` project | Prefer fast unit or analyzer tests. |
| Source generators and analyzers | Matching generator/analyzer tests | Cover diagnostics, code fixes, and generated output. |
| Domain model | Domain or unit tests for the bounded context | Assert business rules through public domain behavior. |
| Application services | Unit or behavior tests for the use case | Keep infrastructure faked unless persistence is the behavior. |
| Infrastructure adapters | Focused integration tests | Assert real provider behavior where value exceeds setup cost. |
| API services | API integration and contract tests | Separate runtime behavior from published contract shape. |
| Web UI | Web/component/UI integration tests | System tests remain thin journey coverage. |
| AppHost and orchestration | Architecture tests or smoke tests | Avoid line-coverage targets for declarative wiring. |

## Measurement model

MTP coverage writes one Cobertura file per test project. Use reports to inspect target assemblies by
the test lane that produced them; do not rely on a single merged percentage to decide whether direct
coverage exists.

Useful local command:

```bash
dotnet ci select
dotnet ci run --coverage
dotnet tool run reportgenerator "-reports:TestResults/selection/execution/results/**/*.cobertura*.xml" \
    "-targetdir:TestResults/CoverageReport" "-reporttypes:Html;Cobertura"
```

Aggregation is useful for exploration, but threshold decisions should still be made at the source
assembly and owning test-lane level.

## Enforcement

The changed-code gate in [quality gates](ci/quality-gates.md#changed-code-policy) counts a changed line as covered only
when a test project that owns its file hits it. A hit from any other test project is reported as incidental and does not
count. Two rules decide ownership:

- A test project named `X.Tests` or `X.Tests.<Type>` owns the source project `X`. For example,
  `ViajantesTurismo.Admin.Api.Tests.Api` owns `ViajantesTurismo.Admin.Api`.
- `coverage.ownership.owners` in `.config/sharedkernel-ci.json` lists every other owner: the test project and the source
  paths it covers. A source project can have several owners.

| Test project | Owns |
| --- | --- |
| `Admin.Application.Tests.Unit` | Admin API, application, application contracts, domain, infrastructure and event worker; `Management.Security`; `DatabaseInitializer` |
| `Admin.Application.Tests` | Admin application and domain |
| `Admin.Api.Tests.Contract` | Admin HTTP, application and integration-event contracts; `Resources`; the OpenAPI and AsyncAPI document sources |
| `Catalog.Application.Tests.Unit` | Catalog API, application, application and integration-event contracts, domain, infrastructure and event worker |
| `Catalog.Application.Tests` | Catalog application |
| `Catalog.Api.Tests.Contract` | Catalog HTTP, application and integration-event contracts |
| `Catalog.Api.Tests.Api` | `Branding.AspNetCore`, whose endpoints only the Catalog API hosts |
| `Branding.Contracts.Http.Tests.Contract` | Branding HTTP and integration-event contracts |
| `AppHost.Tests.Architecture` | The architecture sources of `RepositoryDocumentation` |
| `AppHost.Tests` | Admin, Branding and Catalog infrastructure, `Management.Security` and `DatabaseInitializer` |
| `Management.Web.Tests` | `Management.Web` |
| `Public.Web.Tests` | `Public.Web` |

`AppHost.Tests` owns only the persistence projects and the database initializer: their relational, object-storage and
migration paths run nowhere else. Branding infrastructure keeps its conventional owner, which runs on the EF Core
in-memory provider; `AppHost.Tests` adds the PostgreSQL-only logo storage, reclamation and deployment bootstrap paths. It
owns no application, API or web code, so a handler or an HTTP client that only a
hosted journey reaches needs a test in its own project.

Add an entry when a test project gains focused tests for another project's files; do not add one to make a pull request
pass.

## Threshold guidance

- Prefer 100 percent direct coverage for small pure libraries, analyzers, parsers, value objects,
  and deterministic mapping code when every branch represents behavior.
- Use lower documented minimums for integration adapters, external-provider glue, generated code,
  defensive framework paths, or behavior that is better proven by contract or system tests.
- Do not count transitive application coverage toward a package/library readiness threshold unless
  an explicit exception says why direct tests would be lower value.
- Keep generated code, EF migrations, source-generated output, and framework bootstrap glue out of
  ordinary threshold decisions unless the generated artifact is itself the published contract.

## Exceptions

Every exception should state:

1. source assembly or file pattern
2. why direct coverage is not valuable or not reliable
3. which test lane gives the closest useful signal
4. when to revisit the exception

Broad repository-wide coverage percentages are trend data, not a merge gate.

SharedKernel implementation coverage is owned by the separate library repository. Application
coverage includes `ViajantesTurismo.*` assemblies; package-consumer integration tests remain here.
