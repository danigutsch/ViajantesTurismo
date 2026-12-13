# ADR-050: Schema changes ship as EF Core migrations

## Status

Accepted, 2026-12-12.

**Supersedes** [ADR-046: Governed PostgreSQL migrations](20261118-governed-postgresql-migrations.md).

## Context

The Admin, Catalog, Branding and Management Security databases need the schema of the release
before the hosts that use them start. The schema has two sources of DDL: what the
EF Core model describes, and PostgreSQL objects the model cannot express, such as triggers, functions,
a stored generated column with a deferrable unique constraint, the Catalog event store and the job
scheduler tables that SharedKernel providers own.
[Database initializer](../../src/ViajantesTurismo.DatabaseInitializer/README.md) ·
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
- No application applies migrations. The AppHost declares the migrations of each context with the
  Aspire EF Core integration (`AddEFMigrations`):
    - Run mode applies them with `dotnet ef database update` before any dependent project starts.
    - `aspire publish` writes one migration bundle and one idempotent SQL script per context.
- A deployment runs the bundles with an identity that may change the schema. When a change needs SQL
  approval or edits, it runs the reviewed script of that context instead. Application identities have
  no DDL rights.
- `DatabaseInitializer` runs after the migrations. It bootstraps the Branding revision in every
  environment and seeds synthetic data in Development only. It is also the EF Core startup project of
  the integration.
- A failed bundle, script or initializer run exits nonzero and is run again; EF Core skips the
  migrations that the history table records.
- Release preparation builds the bundles and uploads the scripts for review. Neither is committed.

The workflow and helper conventions are in the
[EF Core migration guidelines](../CODING_GUIDELINES.md#ef-core-migrations).

## Alternatives

| Approach | Assessment |
| --- | --- |
| Reviewed SQL scripts with a repository-owned executor | Rejected. It duplicates the EF history, needs its own journal, lock, checksum and recovery tooling, and must be proven equivalent to the model after every change. |
| DbUp, Flyway or Liquibase | Rejected. Each adds a second migration history and toolchain next to the EF model that already describes the schema. |
| `MigrateAsync` in an application or a one-shot service | Rejected. The process needs DDL rights next to its data access, and nobody can review or run the schema step separately. |
| `dotnet ef database update` against a deployed database | Rejected. It needs the SDK and the source on the deployment machine. It is used for local runs only. |
| EF Core migration bundles, with idempotent scripts for review | Chosen. One history per context, scaffolded from the model, with non-model DDL in one helper per context. |

[EF Core migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/) ·
[Aspire EF Core migrations](https://aspire.dev/integrations/databases/efcore/migrations/) ·
[EF Core deployment strategies](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying) ·
[Custom migration operations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/operations)

## Consequences

- One review covers the model change and its migration. The idempotent script artifact shows the
  exact SQL of a release.
- `migrations has-pending-model-changes` catches model drift; hosted schema tests cover the
  triggers, guards and provider-owned tables that the model does not describe.
- Provider-owned DDL is a frozen copy in the context's helper. A change in the provider's schema
  needs a new migration, and the drift tests fail until it exists.
- `Aspire.Hosting.EntityFrameworkCore` is a preview package. Only the AppHost references it, so it never
  ships with an application, and its version moves with the other Aspire packages.
- EF Core restores a bundle for a runtime. The lock files of the projects in the bundle list `linux-x64`,
  the runtime of the build machines.
- A local database built from another history is recreated, not upgraded.

## Links

- [Architecture decision index](../ARCHITECTURE_DECISIONS.md)
- [EF Core migration guidelines](../CODING_GUIDELINES.md#ef-core-migrations)
- [Database initializer](../../src/ViajantesTurismo.DatabaseInitializer/README.md)
