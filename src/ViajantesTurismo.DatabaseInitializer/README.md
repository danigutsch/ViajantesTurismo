# ViajantesTurismo.DatabaseInitializer

One-shot service that prepares database content before the applications start.

## Purpose

Short-lived process that runs after the EF Core migrations and gates application startup. In every
environment it bootstraps the Branding settings revision. In Development it then atomically initializes
synthetic Admin data. It never changes a schema, so its login needs no DDL rights.

It is also the EF Core startup project of the AppHost's migration resources, which is why it references every project
that owns a migration.

## Responsibilities

- **Branding bootstrap**: Write the first Branding settings revision and its outbox message when the
  store has none
- **Development data initialization**: Atomically populate the complete synthetic Admin data set only
  in Development
- **Startup order**: Runs after the migrations and before the APIs, web applications and workers (via
  `WaitForCompletion()`)

## Design-time EF Core

Use the owning project's design-time factory for scaffolding, model validation, and SQL
generation. The factory reads `ConnectionStrings__<database>`, which Aspire supplies during a local run.
These commands need no connection string, AppHost configuration or database credentials.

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

## Apply migrations locally

`dotnet tool run aspire run` applies the migrations of the four contexts to the local databases before this service
starts. No separate command is needed.

## Apply migrations in a deployment

`dotnet tool run aspire publish --output-path <folder>` writes two files per context to `<folder>/efmigrations`. No
application applies them. For each context, run the bundle or the script, not both.

| File | Use |
| --- | --- |
| `<context>-migrations` | Migration bundle for Linux x64. It needs the ASP.NET Core runtime, but no SDK or source. |
| `<context>-migrations.sql` | Idempotent script for `psql`. Use it when somebody must approve or change the SQL first. |

| Bundle | Connection string variable |
| --- | --- |
| `admin-migrations` | `ConnectionStrings__admin-database` |
| `catalog-migrations` | `ConnectionStrings__catalog-database` |
| `branding-migrations` | `ConnectionStrings__catalog-database` |
| `security-migrations` | `ConnectionStrings__security-database` |

Run every bundle, without arguments, with an identity that may change the schema. Let the deployment platform set the
variable from its secret store. The bundles also accept `--connection`, but an argument is visible in the process list.

A bundle exits nonzero when a migration fails. Correct the cause and run it again: the history table of the context
records the applied migrations, so it continues with the first pending one.

By default `psql` continues after an error and exits with 0, so run a script with `ON_ERROR_STOP`:

```bash
psql -X -v ON_ERROR_STOP=1 -f admin-migrations.sql
```

A script takes no migration lock, so run only one at a time against a database. An edit in a script is unknown to the
migrations and the tests; make a change that every database needs in the migration instead.

After the migrations of all contexts succeed, run this service, then the applications.

## Execution

Starts the Generic Host, runs `DatabaseInitializationWorker` through `InitializationProcess`, stops the host,
and returns an explicit process status. Dependent services wait for successful completion before starting.

Invoke the initializer without a positional command and pass configuration through the usual .NET host
options or environment variables. An unknown positional command returns usage status `2` before the host starts.

A failure stops the process with status `1` and writes only the exception type to standard error. Run it again after
correcting the cause: the Branding bootstrap and the synthetic data are each written once.

## Finalized artifact integrity report

Run this private command from an authorized operations environment. Supply a dedicated read-only
Admin PostgreSQL connection through `VT_DOCUMENT_ARTIFACT_REPORT_CONNECTION` using the environment's
existing secret mechanism. Grant this identity read access to the mapped revision and artifact columns.
The report runs outside service startup and reads through a bounded, read-only PostgreSQL transaction.

```bash
dotnet run --project src/ViajantesTurismo.DatabaseInitializer -- report finalized-artifacts
```

Each page contains up to 100 rows in PostgreSQL UUID order, with only revision ID and integrity status.
To continue, pass `--after` and the last revision UUID. An empty page contains only the column header.
See the [retention and artifact integrity policy](../../docs/operations/document-retention-and-legal-hold.md#artifact-integrity-reconciliation).

## Dependencies

- **Admin and Branding Infrastructure**: Database contexts for the bootstrap and the development data
- **Catalog Infrastructure and Management Security**: Migrations, for the EF Core tooling only
- **ViajantesTurismo.ServiceDefaults**: Service discovery and telemetry
- **Entity Framework Core**: Design-time tooling
