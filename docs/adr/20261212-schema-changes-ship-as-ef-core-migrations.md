# ADR-050: Schema changes ship as EF Core migrations

## Status

Accepted, 2026-12-12.

**Supersedes** [ADR-046: Governed PostgreSQL migrations](20261118-governed-postgresql-migrations.md).

## Context

`MigrationService` brings the Admin, Catalog, Branding and Management Security databases to the
schema of the release before the dependent hosts start. The schema has two sources of DDL: what the
EF Core model describes, and PostgreSQL objects the model cannot express, such as triggers, functions,
a stored generated column with a deferrable unique constraint, the Catalog event store and the job
scheduler tables that SharedKernel providers own.
[Migration service](../../src/ViajantesTurismo.MigrationService/README.md) ·
[PostgreSQL access policy](20260707-postgresql-access-policy.md)

A second, hand-maintained path of reviewed SQL baselines, expansions and a custom executor would
have to stay byte-for-byte equivalent to the EF history and needs its own journal, locking,
checksums and recovery tooling. Nothing has been deployed, so no database depends on that path.

## Decision

EF Core migrations are the only source of the application schema.

- Each context has one `Initial*` migration. Later changes are scaffolded on top of it with
  `dotnet ef migrations add`.
- DDL that EF cannot model lives in one static SQL helper per context (`AdminSchemaSql`,
  `CatalogSchemaSql`, `BrandingSchemaSql`). The `Initial*` migration calls its helper from `Up` and,
  where the helper reverts objects, from `Down`. A later migration adds its own `migrationBuilder.Sql` call. There is no committed SQL
  baseline and no custom migration runner.
- The Catalog event store and its Gallery status indexes are created by the Catalog migration, not
  at runtime. A hosted test compares the migrated event store with the one the SharedKernel
  provider creates.
- `MigrationService` applies the migrations of the four contexts in every environment, then runs
  the Branding revision bootstrap, then seeds synthetic data in Development only. A failed run exits
  nonzero and is retried; it takes no extra locks and opens no long-lived transactions beyond the
  ones EF Core uses for each migration.
- Release preparation generates an idempotent SQL script per context with
  `dotnet ef migrations script --idempotent` as a review artifact. The script is not committed.

The workflow and helper conventions are in the
[EF Core migration guidelines](../CODING_GUIDELINES.md#ef-core-migrations).

## Alternatives

| Approach | Assessment |
| --- | --- |
| Reviewed SQL scripts with a repository-owned executor | Rejected. It duplicates the EF history, needs its own journal, lock, checksum and recovery tooling, and must be proven equivalent to the model after every change. |
| DbUp, Flyway or Liquibase | Rejected. Each adds a second migration history and toolchain next to the EF model that already describes the schema. |
| EF Core migration bundle executed by the deployment | Viable later. It applies the same migrations as `MigrationService` and can replace the startup step without changing where the schema comes from. |
| EF Core migrations applied by `MigrationService` | Chosen. One history per context, scaffolded from the model, with non-model DDL in one helper per context. |

[EF Core deployment strategies](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying) ·
[Custom migration operations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/operations)

## Consequences

- One review covers the model change and its migration. The idempotent script artifact shows the
  exact SQL of a release.
- `migrations has-pending-model-changes` catches model drift; hosted schema tests cover the
  triggers, guards and provider-owned tables that the model does not describe.
- Provider-owned DDL is a frozen copy in the context's helper. A change in the provider's schema
  needs a new migration, and the drift tests fail until it exists.
- The startup login of `MigrationService` needs DDL rights on the application schemas.
- A local database built from another history is recreated, not upgraded.

## Links

- [Architecture decision index](../ARCHITECTURE_DECISIONS.md)
- [EF Core migration guidelines](../CODING_GUIDELINES.md#ef-core-migrations)
- [Migration service](../../src/ViajantesTurismo.MigrationService/README.md)
