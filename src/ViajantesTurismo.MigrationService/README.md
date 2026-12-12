# ViajantesTurismo.MigrationService

Database initialization service for application startup.

## Purpose

Short-lived process that gates application startup on the database schemas. In every environment it
applies the Entity Framework Core migrations of the Admin, Catalog, Branding and Management Security
contexts and bootstraps the Branding settings revision. In Development it then atomically initializes
synthetic Admin data.

## Responsibilities

- **Schema**: Apply pending EF Core migrations, which are the only source of the application schema
  ([ADR-050](../../docs/adr/20261212-schema-changes-ship-as-ef-core-migrations.md))
- **Branding bootstrap**: Write the first Branding settings revision and its outbox message when the
  store has none
- **Development data initialization**: Atomically populate the complete synthetic Admin data set only
  in Development
- **Startup Order**: Runs before API service starts (via `WaitForCompletion()`)
- **EF Core Tooling**: Each migration-owning project provides a design-time factory

## Design-time EF Core

Use the owning project's design-time factory for scaffolding, model validation, and SQL
generation. The factory uses a deterministic placeholder, so these operations run without
AppHost configuration or database credentials.

```bash
project=src/ViajantesTurismo.Admin.Infrastructure
context=AdminWriteDbContext
dotnet tool run dotnet-ef -- migrations list --no-connect \
  --project "$project" --startup-project "$project" --context "$context"
dotnet tool run dotnet-ef -- migrations has-pending-model-changes \
  --project "$project" --startup-project "$project" --context "$context"
dotnet tool run dotnet-ef -- migrations script --idempotent \
  --project "$project" --startup-project "$project" --context "$context" --output admin.sql
```

| Owning project under `src/` | Context | Custom SQL helper |
| --- | --- | --- |
| `ViajantesTurismo.Admin.Infrastructure` | `AdminWriteDbContext` | `AdminSchemaSql` |
| `ViajantesTurismo.Catalog.Infrastructure` | `CatalogDbContext` | `CatalogSchemaSql` |
| `ViajantesTurismo.Branding.Infrastructure` | `BrandingDbContext` | `BrandingSchemaSql` |
| `ViajantesTurismo.Management.Security` | `ManagementSecurityDbContext` | None |

The read and transport contexts share schemas and history with their owners. Each context has one
`Initial*` migration; the Catalog one also creates the event store and its Gallery status indexes.
The [migration guidelines](../../docs/CODING_GUIDELINES.md#initial-migrations-and-custom-sql)
describe the custom SQL helpers and how to recreate a local database built from another history.
Release preparation publishes the idempotent script of each context as a build artifact.

## Execution

Starts the Generic Host, runs `DatabaseInitializationWorker` through `MigrationProcess`, stops the host,
and returns an explicit process status. Dependent services wait for successful completion before starting.

Invoke the initializer without a positional command and pass configuration through the usual .NET host
options or environment variables. An unknown positional command returns usage status `2` before the host starts.

The initializer applies the migrations of the four contexts in order, Admin, Catalog, Branding and
Management Security, each in the transactions EF Core uses for a migration. A failure stops the process
with status `1` and writes only the exception type to standard error. Run it again after correcting the
cause: applied migrations are recorded in each context's history table, so a retry continues with the
first pending one. The initializer's login needs DDL rights on the application schemas.

## Finalized artifact integrity report

Run this private command from an authorized operations environment. Supply a dedicated read-only
Admin PostgreSQL connection through `VT_DOCUMENT_ARTIFACT_REPORT_CONNECTION` using the environment's
existing secret mechanism. Grant this identity read access to the mapped revision and artifact columns.
The report runs outside service startup and reads through a bounded, read-only PostgreSQL transaction.

```bash
dotnet run --project src/ViajantesTurismo.MigrationService -- report finalized-artifacts
```

Each page contains up to 100 rows in PostgreSQL UUID order, with only revision ID and integrity status.
To continue, pass `--after` and the last revision UUID. An empty page contains only the column header.
See the [retention and artifact integrity policy](../../docs/operations/document-retention-and-legal-hold.md#artifact-integrity-reconciliation).

## Dependencies

- **Admin, Catalog, Branding, and Management Security Infrastructure**: Database contexts and migrations
- **ViajantesTurismo.ServiceDefaults**: Service discovery and telemetry
- **Entity Framework Core**: Migration execution
