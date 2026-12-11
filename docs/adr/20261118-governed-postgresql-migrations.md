# ADR-046: Governed PostgreSQL migrations

## Status

Proposed for review. The migration service implements the read-only planner, the executor phases,
[schema change ownership](../../src/ViajantesTurismo.MigrationService/README.md#schema-change-ownership)
and per-command [execution reports](../../src/ViajantesTurismo.MigrationService/README.md#execution-report).
Production deployment wiring, old and new application rehearsal, and verified baseline scripts and
roles for each context remain prerequisites for cutover.

## Context

`MigrationService` applies the Admin, Catalog, Branding, and Management Security EF migrations
before the dependent hosts start. It also initializes the Catalog event store and bootstraps
Branding revisions. It seeds synthetic Admin data in Development. The shared PostgreSQL access
policy already calls for credentials scoped to each capability.
[Migration service](../../src/ViajantesTurismo.MigrationService/README.md) ·
[PostgreSQL access policy](20260707-postgresql-access-policy.md)

Production deployment needs reviewed SQL, compatibility across an application rollout, a record
of the exact executed bytes, and a reproducible recovery path. EF migration history establishes
which EF migrations a database has seen. Data backfill checkpoints, release compatibility, and
recovery rehearsal need separate records.

## Decision

Use versioned PostgreSQL scripts and a repository-owned .NET executor as the production
deployment input. Keep EF design-time factories, migrations, and snapshots for model scaffolding,
drift detection, and script provenance. Review generated SQL and provider-specific setup
together. Retain the existing Aspire migration and initialization flow for local development
and tests during adoption. The protected production deployment invokes the executor with
separate credentials before rolling out the matching application release.
`SchemaChanges:Owner` names the owner of schema changes for the startup initializer. Outside
Development it defaults to the governed executor. The initializer then verifies the expected
schema state read-only and stops the rollout when a database is behind.
[EF Core deployment strategies](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying)

The manifest, recovery, ownership and adoption rules are maintained in the
[governed migration contract](../../src/ViajantesTurismo.MigrationService/README.md#governed-migration-contract).

## Alternatives

| Approach | Assessment |
| --- | --- |
| EF CLI, bundle, or runtime migration | Useful for local initialization and model scaffolding. Reviewed script content and a first-class data and recovery lifecycle are the production boundary. |
| DbUp | Supports SQL migration journals and configurable transaction modes. The proposed phased checkpoints, role checks, and recovery evidence would still need a separate orchestration layer. |
| Flyway | Has mature versioned migrations and checksum validation. The application-specific release gates and resumable data journal would remain custom, and deployment would add a separate runtime toolchain. |
| Liquibase | Provides changesets and a tracked changelog. The proposed production inputs already use PostgreSQL SQL and require custom data and recovery evidence. |
| Repository-owned .NET executor | Reuses the PostgreSQL client and release toolchain, with reviewable SQL and testable application-specific gates. The repository owns ordering, journaling, concurrency, and failure behavior. |

[DbUp journaling](https://dbup.readthedocs.io/en/latest/more-info/journaling/) ·
[Flyway validation](https://documentation.red-gate.com/flyway/reference/commands/validate) ·
[Liquibase changelog tracking](https://docs.liquibase.com/concepts/tracking-tables/databasechangelog-table.html)

## Consequences

EF changes continue to get model-drift coverage. The approved production identity applies only
the reviewed release artifacts. Every context owner must maintain scripts, explicit preconditions,
and recovery evidence. Outside Development the startup initializer runs no DDL unless the
environment sets `SchemaChanges:Owner` to `RuntimeMigrations`. An environment that relies on the
governed default depends on the baseline and rehearsal coverage of the migration contract. The initializer check
covers EF migration history and the presence of the event-store tables. Column-level drift stays
with the reviewed verification scripts.

## Links

- [Architecture decision index](../ARCHITECTURE_DECISIONS.md)
- [EF Core migration contribution guide](../CODING_GUIDELINES.md#ef-core-migrations)
- [Migration service and plan command](../../src/ViajantesTurismo.MigrationService/README.md#governed-migration-planning)
- [Initial migration executor and role provisioning](../../src/ViajantesTurismo.MigrationService/README.md#governed-migration-execution)
