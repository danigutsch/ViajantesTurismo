# Production C# metrics baseline

The application baseline uses Linux x64, SDK 11.0.100, Release, and a locked restore of application revision
`a12f25b915dd2c805dd9c3d0c95309c53b3aeb92` with SharedKernel candidate `0.1.0-alpha.1041.1`.
The metrics engine is SharedKernel revision `029a329c30ba9d89bf852e70516cf18e7d5617c0`, pinned independently
in [Solution Build](../../.github/workflows/ci.yml). The [quality gates](quality-gates.md#production-code-metrics)
describe how to reproduce the reports, apply the bounds and retire allowances.

The inventory includes all 30 projects under `src/` and both maintained .NET tools under `scripts/` at that revision.
Architecture.Analyzers targets `netstandard2.0`. The other 31 target `net11.0`.
Architecture.Analyzers has since been removed, because SharedKernel analyzer packages supply its rules. Its figures
below describe the measured revision only, and its allowances are retired.
The two benchmark projects and 21 test or test-support projects are separate workloads.

## Coverage of the measurements

The tool examines evaluated MSBuild C# compile items, preprocessor symbols and assembly references for each project.
It merges partial type declarations and counts explicit bodies of methods, constructors and operators. The source span
includes the declaration, formatting and body. C# source files checked in from EF scaffolding participate. Generated
Razor and source-generator output, enum declarations, top-level programs, accessors, lambdas, local functions and primary
constructors lack independent routine rows. Unresolved symbols can undercount coupling. Review generated mediator wiring,
minimal API handler lambdas, positional records and injected primary-constructor dependencies in their native context.

Catalog.IntegrationEventWorker and both script projects consist of top-level programs and emit empty type arrays.
Admin.Contracts.IntegrationEvents and Catalog.Contracts.IntegrationEvents have measured types but no explicit routine
bodies. The web projects include their C# code-behind while 98 tracked Razor files have no direct measurements.
A dash in the inventory denotes an empty measurement population.

Cohesion uses connected pairs divided by all pairs of eligible, non-private or explicit-interface instance methods.
The review population requires four such methods and declared instance storage. The tool counts explicit fields and compiler
backing fields, so a computed property or an interface property alone is insufficient.
The numerator includes shared state reached through same-type calls, but captured primary-constructor parameters can go
unrecognized. For example, PaymentInstructionWorkflow reads injected collaborators across its operations and measures zero
cohesion. Check the method-to-member evidence before suggesting a change in responsibility.

## Role comparison

Each comparison uses the inclusive targets. The role table counts individual measurements outside them before
allowances. “Eligible” counts stateful types with four or more eligible methods. “Low cohesion” counts eligible
types below 0.30. Project names omit the common `ViajantesTurismo.` prefix.

| Role | Projects | Types | Routines | Eligible | Cognitive >15 | Branch >20 | Params >7 | Lines >60 | Coupling >30 | Cohesion <0.30 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Application | 2 | 380 | 552 | 7 | 1 | 4 | 6 | 16 | 23 | 6 |
| Contracts | 8 | 273 | 299 | 18 | 0 | 0 | 1 | 0 | 11 | 17 |
| Domain | 2 | 184 | 924 | 17 | 1 | 12 | 30 | 18 | 11 | 0 |
| HTTP | 3 | 89 | 356 | 1 | 0 | 0 | 18 | 8 | 27 | 1 |
| Hosts and shared services | 7 | 65 | 178 | 3 | 2 | 4 | 8 | 5 | 5 | 0 |
| Persistence and security | 4 | 242 | 664 | 27 | 0 | 3 | 3 | 66 | 29 | 24 |
| Repository tooling | 4 | 13 | 76 | 0 | 2 | 2 | 1 | 3 | 2 | 0 |
| Web UI | 2 | 97 | 272 | 5 | 0 | 1 | 1 | 3 | 8 | 0 |
| Total | 32 | 1343 | 3321 | 78 | 6 | 26 | 68 | 119 | 116 | 48 |

## Project inventory

| Project | Role | Types | Routines | Eligible | Cognitive max | Branch max | Params max | Lines max | Coupling max | Low cohesion | Cohesion min |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Admin.Api | HTTP | 58 | 245 | 0 | 9 | 14 | 10 | 116 | 80 | 0 | — |
| Admin.Application | Application | 311 | 435 | 5 | 13 | 26 | 10 | 114 | 76 | 4 | 0.000 |
| Admin.Contracts.Application | Contracts | 133 | 57 | 0 | 5 | 7 | 7 | 41 | 34 | 0 | — |
| Admin.Contracts.Http | Contracts | 53 | 156 | 10 | 7 | 14 | 7 | 52 | 50 | 9 | 0.000 |
| Admin.Contracts.IntegrationEvents | Contracts | 3 | 0 | 0 | — | — | — | — | 4 | 0 | — |
| Admin.Domain | Domain | 156 | 785 | 13 | 18 | 63 | 22 | 90 | 70 | 0 | 0.333 |
| Admin.Infrastructure | Persistence and security | 140 | 400 | 17 | 9 | 29 | 6 | 2194 | 163 | 16 | 0.000 |
| Admin.IntegrationEventWorker | Hosts and shared services | 4 | 4 | 0 | 1 | 3 | 2 | 34 | 20 | 0 | — |
| AppHost | Hosts and shared services | 11 | 59 | 0 | 12 | 21 | 8 | 58 | 48 | 0 | — |
| Architecture.Analyzers | Repository tooling | 5 | 67 | 0 | 21 | 33 | 5 | 84 | 73 | 0 | — |
| Architecture.Tool | Repository tooling | 0 | 0 | 0 | — | — | — | — | — | 0 | — |
| AsyncApi.Tool | Repository tooling | 0 | 0 | 0 | — | — | — | — | — | 0 | — |
| Branding.AspNetCore | HTTP | 10 | 37 | 1 | 6 | 7 | 7 | 63 | 89 | 1 | 0.100 |
| Branding.Contracts.Http | Contracts | 8 | 15 | 1 | 4 | 14 | 4 | 37 | 29 | 1 | 0.000 |
| Branding.Contracts.IntegrationEvents | Contracts | 3 | 1 | 0 | 1 | 3 | 1 | 9 | 7 | 0 | — |
| Branding.Infrastructure | Persistence and security | 29 | 80 | 2 | 10 | 12 | 13 | 453 | 54 | 1 | 0.000 |
| Catalog.Api | HTTP | 21 | 74 | 0 | 10 | 16 | 10 | 100 | 113 | 0 | — |
| Catalog.Application | Application | 69 | 117 | 2 | 18 | 23 | 7 | 187 | 87 | 2 | 0.000 |
| Catalog.Contracts.Application | Contracts | 48 | 1 | 0 | 0 | 2 | 1 | 4 | 13 | 0 | — |
| Catalog.Contracts.Http | Contracts | 21 | 69 | 7 | 4 | 5 | 8 | 45 | 49 | 7 | 0.000 |
| Catalog.Contracts.IntegrationEvents | Contracts | 4 | 0 | 0 | — | — | — | — | 5 | 0 | — |
| Catalog.Domain | Domain | 28 | 139 | 4 | 9 | 14 | 7 | 65 | 37 | 0 | 0.333 |
| Catalog.Infrastructure | Persistence and security | 66 | 177 | 8 | 12 | 14 | 6 | 847 | 58 | 7 | 0.000 |
| Catalog.IntegrationEventWorker | Hosts and shared services | 0 | 0 | 0 | — | — | — | — | — | 0 | — |
| DatabaseObservability | Hosts and shared services | 2 | 1 | 0 | 2 | 5 | 1 | 34 | 15 | 0 | — |
| Management.Security | Persistence and security | 7 | 7 | 0 | 0 | 1 | 2 | 62 | 20 | 0 | — |
| Management.Web | Web UI | 82 | 213 | 4 | 14 | 21 | 11 | 114 | 66 | 0 | 0.500 |
| MigrationService | Hosts and shared services | 36 | 101 | 3 | 19 | 23 | 12 | 114 | 54 | 0 | 0.500 |
| Public.Web | Web UI | 15 | 59 | 1 | 10 | 17 | 6 | 44 | 47 | 0 | 0.600 |
| RepositoryDocumentation | Repository tooling | 8 | 9 | 0 | 12 | 9 | 10 | 47 | 22 | 0 | — |
| Resources | Hosts and shared services | 7 | 3 | 0 | 2 | 7 | 1 | 17 | 9 | 0 | — |
| ServiceDefaults | Hosts and shared services | 5 | 10 | 0 | 1 | 2 | 3 | 21 | 22 | 0 | — |

## Target selection and remaining hotspots

- Six of 3,321 routines exceed cognitive complexity 15 and 26 exceed branch complexity 20. Both counts are small
  enough to review individually. The largest branch count is 63 in `DocumentAuditRecord.IsValidReasonCode`.
  It validates the operation/reason combinations in the audit contract. The largest cognitive score is 21 in the
  architecture analyzer’s `AppendUriComponent`.
- Sixty-eight signatures exceed seven parameters, including 30 in the two domain assemblies. The largest is
  `DocumentDraft`’s 22-parameter constructor. Gate new signatures at seven and keep the exact existing bounds
  while reviewing the data and invariants each signature represents.
- Of 119 routines longer than 60 physical lines, 53 live in `Migrations/`. The Admin EF model snapshot and its
  latest migration designer each span 2,194 lines. The length gate covers the other 66 outliers with individual
  allowances, including 13 hand-written persistence routines. Migration routines still receive the other three checks.
- Coupling exceeds 30 for 116 types. Admin’s `InfrastructureDependencyInjection` registers services spanning 163 types.
  Among the HTTP projects 27 of 89 types cross 30, compared with 11 of 184 domain types. Use the role and concrete
  references to decide whether to move behavior. A hard type cap on composition code would reward registration wrappers.
- Forty-eight of 78 eligible types fall below 0.30 cohesion, including 17 of 18 in contracts and zero of 17 in domain.
  `BookingsApiClient` measures zero across 12 methods while the methods use a shared primary-constructor collaborator.
  The state proxy can guide inspection of aggregate boundaries. Enforcing the ratio across these roles would also
  flag ordinary clients and repositories.

There are 166 blocking-metric allowances across 16 projects. Each stores the original measured value for a single
metric and signature. Project maintainers own their entries. Review them when changing the symbol and refresh this
inventory at the next architecture review.

## Below-threshold change

Catalog’s `PhotoCredit` used an out value and an error dictionary to translate the validation result from
`ContentAttribution`. Returning the typed result directly retains field error names and validation order and removes
the intermediate dictionary. Tests cover two invalid revisions and verify the published credit retains its original fields.

| Measurement | Before | After |
| --- | ---: | ---: |
| Attribution helper parameters | 3 | 1 |
| Attribution helper physical lines | 30 | 16 |
| Attribution helper branch complexity | 3 | 2 |
| Attribution helper cognitive complexity | 2 | 1 |
| PhotoCredit type coupling | 29 | 27 |
| PhotoCredit cohesion | 0.60 | 0.60 |
