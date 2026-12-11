# ViajantesTurismo.MigrationService

Database initialization service for application startup.

## Purpose

Short-lived process that gates application startup on the database schemas. In Development it
applies the Entity Framework Core migrations itself and atomically initializes synthetic Admin data.
In every other environment it changes nothing by default. It verifies that the
[governed executor](#governed-migration-execution) already brought each database to the state this
release expects, and fails when one is behind.

## Responsibilities

- **Schema ownership**: Apply pending EF Core migrations, or verify the governed schema state without
  writing, as selected by [`SchemaChanges:Owner`](#schema-change-ownership)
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
dotnet tool run dotnet-ef -- migrations script 0 \
  --project "$project" --startup-project "$project" --context "$context" --output admin.sql
```

| Owning project under `src/` | Context |
| --- | --- |
| `ViajantesTurismo.Admin.Infrastructure` | `AdminWriteDbContext` |
| `ViajantesTurismo.Catalog.Infrastructure` | `CatalogDbContext` |
| `ViajantesTurismo.Branding.Infrastructure` | `BrandingDbContext` |
| `ViajantesTurismo.Management.Security` | `ManagementSecurityDbContext` |

The read and transport contexts share schemas and history with their owners. The Catalog
provider initializes the event-store schema separately. The
[governed migration decision](../../docs/adr/20261118-governed-postgresql-migrations.md)
describes the production script adoption and rehearsal.

The [PostgreSQL baseline rehearsal](Baselines/PostgreSql/README.md) records the fresh SQL inputs,
checksums and verification against the owning contexts.

Each context starts with an `Initial*` migration from the pre-launch history reset. Use the offline migration list
above for the complete sequence. Local databases created before the reset require recreation. See the
[history reset guidance](../../docs/CODING_GUIDELINES.md#migration-history-reset-before-launch).

## Execution

Starts the Generic Host, runs `DatabaseInitializationWorker` through `MigrationProcess`, stops the host,
and returns an explicit process status. Dependent services wait for successful completion before starting.

Invoke the initializer without a positional command and pass configuration through the usual .NET host
options or environment variables. An unknown positional command returns usage status `2` before the host starts.

## Schema change ownership

`SchemaChanges:Owner` (environment variable `SchemaChanges__Owner`) selects who may change the
application schemas when the initializer runs. The host validates the option when it starts.

| Value | Initializer behavior |
| --- | --- |
| `GovernedExecutor` | Read-only check. The EF history of the Admin, Catalog, Branding and Management Security contexts must record every migration of this build, and the Catalog event-store tables must exist. The initializer runs no DDL and no Branding bootstrap. |
| `RuntimeMigrations` | Applies the EF migrations of the four contexts, initializes the event-store schema and runs the Branding revision bootstrap. |

When the option is unset, the owner is `RuntimeMigrations` in the Development environment and
`GovernedExecutor` in every other one. AppHost run mode starts the initializer in Development, so
local runs and the hosted tests keep initializing empty databases. A published deployment starts it
without that environment and gets the governed check.

With `GovernedExecutor` the initializer fails closed. When a database is behind, the process logs
one error per store with the store name, the number of unrecorded migrations and the first one. It
exits with status `1` and writes `ViajantesTurismo.MigrationService.GovernedSchemaStateException`
to standard error. Dependent services wait for successful completion, so none of them starts
against a schema older than its code. Run the governed `execute` command for the release and start
the initializer again. A database ahead of this release passes, because expansion runs before the
matching application rolls out. The check reads the EF history tables and the PostgreSQL catalog.
In such an environment the initializer's logins need only `USAGE` on the application schemas and
`SELECT` on the history tables.

Setting `RuntimeMigrations` outside Development is an explicit decision for an environment without
the governed lifecycle, such as a disposable preview. The initializer logs a warning on each run.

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

## Governed migration planning

Use the native plan command to validate a release manifest and its artifacts before the database
phase. The command runs without starting the service host or opening a database connection.

```bash
dotnet run --project src/ViajantesTurismo.MigrationService -- \
  plan path/to/manifest.json --from 2026.11.1
```

The [manifest contract](#migration-manifest)
defines the phases, recovery modes, and artifact fields. Use a UTF-8 JSON manifest no larger
than 1 MiB and give each artifact a relative path and SHA-256 digest. Every phase needs ordered
steps or an explicit omission. The verification phase always needs a step. The command prints
the validated identifiers, ordered phases, and digests on success. It returns 1 for an invalid
manifest or artifact and 2 for incorrect arguments.

## Governed migration execution

The `execute` command prepares schema expansion, concurrent indexes, resumable data batches,
and read-only verification. Two explicit commands handle later contract steps and the
executable recovery declared by the migration. Keep production promotion gated on the
complete lifecycle rehearsal in the
[governed migration decision](#adoption-and-rehearsal).

The protected release job supplies `VT_MIGRATION_OWNER_CONNECTION` and
`VT_MIGRATION_VERIFIER_CONNECTION` using the secret provider. Preparation with a `data` step
also requires `VT_MIGRATION_DATA_CONNECTION`. All connections name the same database on a
single direct PostgreSQL primary endpoint and use separate scoped logins. The executor
rejects logins that hold or are members of roles with superuser, database or role creation,
replication, or row-level security bypass attributes. The advisory lock requires a dedicated
PostgreSQL session across transactions.

```bash
dotnet run --project src/ViajantesTurismo.MigrationService -- \
  execute path/to/manifest.json --from 2026.11.1
```

Provision the journal schema in the target database with the deployment owner as its owner.
The executor creates the attempt table and any batch checkpoint storage in the selected schema.
Leave `journalSchema` omitted to use the existing `governed_migration` journal. In a shared database,
a context with its own journal declares `journalSchema` as `governed_migration_` followed by its
context identifier. The identifier uses lowercase ASCII letters, digits and underscores, and the
schema name has at most 63 characters. For example, provision `governed_migration_catalog` and
`governed_migration_branding` for separately scoped owners in the same Catalog database. Keep a
context's selected schema across its releases, including retries and recovery. The owner keeps
access to its application schema and its journal. All deployment logins need `CONNECT`
and `TEMPORARY` for the session-local functions. Give the verifier only the schema usage and
SELECT permissions its gates need. Grant the data login only schema usage and the DML its
backfills need. It uses the executor-installed checkpoint function without direct journal table
privileges. Keep application runtime identities out of the deployment roles and the journal.

Use reviewed PostgreSQL SQL in UTF-8 without a byte order mark, up to 16 MiB per script. The
executor checks the original bytes before connecting and checks the exact bytes again immediately
before their step. Expansion SQL runs in one transaction with the completed journal entry.
Verification runs with the verifier login in a read-only transaction and must return one row and
one PostgreSQL Boolean column with value `true`. Failed or interrupted verification can run again
without repeating completed expansion. The context lock rejects a concurrent executor.

A retry uses the same manifest bytes, selected source release, and script digests. A previous
session's open attempt becomes failed with code `interrupted` after the retry acquires the context
lock. The journal keeps the old attempts. Process status 0 means every step selected by the
command completed, 1 means validation or execution failed, 2 means incorrect usage, and 130 means the operator interrupted
the command. The source release is supplied by the protected deployment job.

### Execution report

Add `--report <path>` as the last option of `execute`, `contract` or `recover` to write a review
artifact for a rehearsal or an execution. The path must name a new file in an existing directory.
The executor checks this before it connects and never replaces an earlier report, so use one path
per invocation.

```bash
dotnet run --project src/ViajantesTurismo.MigrationService -- \
  execute path/to/manifest.json --from 2026.11.1 --report path/to/rehearsal-1.json
```

The report is indented UTF-8 JSON with `schemaVersion` `1`.

| Field | Content |
| --- | --- |
| `action`, `context`, `migrationId`, `manifestSha256`, `sourceRelease`, `targetRelease`, `toolVersion` | The invocation and the exact manifest it ran |
| `startedAt`, `finishedAt`, `durationMilliseconds` | Executor clock and elapsed time of the whole run, including connection setup and journal work |
| `outcome`, `failureCode` | `completed`, `prepared` while contract steps remain, `failed` or `interrupted`. The code is set for a failure outside any step. |
| `steps[].id`, `phase`, `order`, `transaction`, `scriptSha256` | The journal identity of each step this command selects, in execution order |
| `steps[].timeoutSeconds`, `steps[].lockTimeoutSeconds` | The statement and lock budgets the manifest declares and the executor applied |
| `steps[].startedAt`, `finishedAt`, `durationMilliseconds` | Timing of the whole step. These are `null` for a step that did not run. |
| `steps[].outcome`, `steps[].failureCode` | `completed`, `alreadyCompleted`, `failed` or `notStarted`, with the same sanitized code the command prints |
| `steps[].affectedRows`, `steps[].batches` | Rows and batches a `data` step committed in this invocation. These are `null` for other steps. |
| `totals` | Step counts by outcome, summed affected rows and summed step duration |

Budgets apply to each statement. A `data` step runs one statement per batch, so compare its
duration divided by `batches` with `timeoutSeconds`. The duration of an `online` step also covers
its catalog check and verification script. A resumed `data` step reports only the rows of this
invocation. The journal keeps the cumulative checkpoints.

The report contains manifest identifiers, digests, budgets, timing, counts and failure codes. It
contains no SQL text, parameter values, connection settings or database error messages. With
`--report` the command also prints the SHA-256 of the written file and one `report totals` line.
Attach the file and that digest to the rehearsal result. A run that fails after manifest
validation still writes its report. An interrupted run writes it before returning status 130. A
report that cannot be written turns a successful status into 1.

### Online index expansion

An `expand` step with transaction policy `online` declares `onlineIndex` and a separately
hashed `verify` script. The declaration specifies the target schema and table, the index
name, one to 32 ordered and distinct B-tree key columns, and whether the index is unique.
Each identifier uses lowercase ASCII letters, digits, and underscores, begins with a
letter or underscore, and has at most 63 characters.

```json
{
  "schema": "migration_fixture",
  "table": "entries",
  "name": "entries_lookup",
  "columns": ["category", "position"],
  "unique": false
}
```

The SQL artifact is the one statement below for this declaration. Quote every identifier,
use `CREATE UNIQUE INDEX` when `unique` is true, and include the final semicolon. The
artifact may end with one LF newline. The planner and executor check the declaration
against those exact bytes before the executor connects.

```sql
CREATE INDEX CONCURRENTLY "entries_lookup" ON "migration_fixture"."entries" USING btree ("category", "position");
```

The attempted operation is journaled before dispatch. The schema owner executes the
statement outside a transaction block on the session that holds the context lock. The
verifier checks the index definition and its PostgreSQL validity, then runs the reviewed
read-only `verify` script. Both checks must pass before the owner completes the attempt.

A first attempt requires the index name to be vacant. A retry with the same manifest
rechecks an index previously attempted by that migration. It reruns the catalog check
and verifier on a matching ready index, and can start another build if the name is vacant.
An invalid or conflicting object stops the run and stays available for inspection.
Use the reviewed recovery procedure before retrying after an invalid build. Read-only
verification and the remaining ordered migration steps follow the completed online expansion.

### Resumable data scripts

A `data` step declares transaction policy `batched`, a stable `checkpoint` key, and a
separately hashed, read-only `verify` script. A batch script uses one reviewed SQL statement.
Parameter `$1` is the last committed `bigint` cursor, initially zero. Parameter `$2` is
the maximum batch size as an `integer`, currently 1,000. Use a stable ordering and an ordinal
cursor that contains no personal data. Keep the selection within the supplied row limit and
the declared timeout.

The statement returns exactly one row with a `bigint` next cursor, an `integer` affected
count, and a `boolean` that marks completion. An advancing cursor requires a positive
affected count within the limit. An empty terminal batch returns the original cursor and
zero affected rows. An invalid result or a nonterminal batch without progress rolls back.

Each batch changes application data and appends its cursor, affected count, and completion
state together in PostgreSQL. The executor revalidates the batch artifact before each
dispatch and confirms the original owner connection before recording the checkpoint. A retry
skips committed batches and starts from the journaled cursor. A terminal
batch still requires the step's verification script to return one true PostgreSQL Boolean.
A failed gate leaves the data attempt incomplete, so the retry rechecks that gate without
repeating the batch writes. After that gate passes, the manifest continues to its ordered
verification phase.

### Branding revision bootstrap

For the `branding` context, a batched data step can declare
`"operation": "brandingRevisionBootstrap"`. Use the reviewed
[`branding-bootstrap-ready.sql`](Baselines/PostgreSql/branding-bootstrap-ready.sql) as `script`
and [`branding-bootstrap-verify.sql`](Baselines/PostgreSql/branding-bootstrap-verify.sql) as
`verify`, each with its own digest. Both scripts run through the verifier's read-only connection.
The readiness check runs before the batch. The postcondition checks the committed current
revision and also runs when an interrupted deployment resumes from the terminal checkpoint.

Apply the [governed Catalog and Branding schema steps](Baselines/PostgreSql/README.md) first,
including their workflow-correlation expansions. The app's Branding store runs through the
scoped data connection. It writes the initial settings revision, typed outbox message and
terminal checkpoint in the same transaction. When the store already has settings, the step
records a terminal checkpoint with zero changes. The running Branding relay publishes the
committed outbox row after deployment.

### Contract after application retirement

A manifest can include ordered atomic `contract` steps. The `execute` command leaves them
pending while the previous application remains compatible. The protected deployment job
runs `contract` after it verifies retirement of every declared source release and a
successful recovery rehearsal for the target. The job authenticates its retirement receipt
and supplies the digest through the same protected configuration that selects the database.
The executor verifies the receipt's bytes, release and target bindings, and completion of
the prior migration phases before dispatching any contract SQL.

```bash
dotnet run --project src/ViajantesTurismo.MigrationService -- \
  contract path/to/manifest.json --from 2026.11.1 \
  --retirement path/to/retirement.json --sha256 <receipt-sha256>
```

Use a UTF-8 JSON receipt no larger than 64 KiB. It contains `schemaVersion` with value `1`,
`context`, `migrationId`, `manifestSha256`, `targetRelease`, all `retiredSourceReleases`,
`deploymentTarget`, `database`, `recoveryEvidenceSha256`, and `recoveryRehearsalPassed`
with value `true`. The protected job sets `VT_MIGRATION_DEPLOYMENT_TARGET` to the receipt's
target identifier. The receipt's database name must match the configured owner connection.
The journal stores the receipt SHA-256 with each dispatched contract step. The contract SQL
and completed attempt commit together under the context lock.

### Declared recovery

For `reversible` or `compensating` recovery, the manifest names reviewed SQL in `recovery.script`,
a separately hashed read-only gate in `recovery.verify`, and the reviewed rehearsal evidence
in `recovery.evidence`. `recovery.timeoutSeconds` and `recovery.lockTimeoutSeconds` default to
60 and 30 seconds. Restore-based and forward-only procedures run through the protected
operator procedure with their own validation. They provide their recovery evidence by digest.

```bash
dotnet run --project src/ViajantesTurismo.MigrationService -- \
  recover path/to/manifest.json --from 2026.11.1
```

`recover` checks the original exact manifest and source release and requires prior mutation
history. It records the recovery script and its completion with the mutation in one
transaction. The verifier then checks the recovery gate on its separate read-only session.
A retry can finish the gate without repeating SQL that already committed. Once recovery
starts, preparation and contract for the same manifest are fenced. Apply a separately
reviewed forward migration to continue from the recovered state. Production rehearsal
includes reads by the application versions and grants as well as the SQL gate.

## Governed migration contract

[ADR-046](../../docs/adr/20261118-governed-postgresql-migrations.md) makes reviewed PostgreSQL scripts and this
executor the production deployment input. These rules define the contract the executor enforces.

### Migration manifest

Track a versioned manifest and scripts as reviewable source. Bind promotion to their paths and
SHA-256 digests in an attested release artifact. Validate the manifest, supported source release,
and exact contents of every listed script before contacting the database.

| Field | Contract |
| --- | --- |
| `schemaVersion`, `migrationId`, `context` | Versioned contract and stable migration identity within its owning context |
| `journalSchema` | Optional provisioned schema bound to a context sharing a database. Omission selects the existing default journal. |
| `sourceReleases`, `targetRelease` | Explicit supported predecessors and the release this migration prepares |
| `steps[].phase`, `steps[].order` | Unique, ordered steps for expansion, data, verification, and contract |
| `omittedPhases[].phase`, `omittedPhases[].reason` | Reviewed omissions for phases with no step |
| `steps[].script`, `steps[].sha256` | Manifest-relative regular file inside the artifact and the digest of its exact bytes |
| `steps[].transaction`, `steps[].timeoutSeconds`, `steps[].lockTimeoutSeconds` | Atomic, batched, or online execution with bounded statement and lock waits |
| `steps[].checkpoint`, `steps[].verify` | Stable batch progress key for resumable data steps and a separately hashed verification script where needed |
| `steps[].operation` | Optional typed Branding revision bootstrap in the Branding data phase. Its script is a read-only readiness check. |
| `steps[].onlineIndex` | Explicit index identity and ordered B-tree keys for concurrent index expansion |
| `steps[].destructive` | Explicit review classification. Destructive steps belong to the contract phase. |
| `recovery.kind`, `recovery.evidence`, `recovery.script` | Recovery method, content-addressed evidence, and required SQL for reversible or compensating recovery |
| `recovery.verify`, `recovery.timeoutSeconds`, `recovery.lockTimeoutSeconds` | Read-only recovery gate and bounded waits for executable recovery |

Expansion keeps the previous application release functional. Data steps can commit bounded batches.
Verification checks the expected data and application behavior. Contract steps require evidence
that the previous application version has been retired. A phase with no work is declared explicitly
with its reason. Verification is required on every manifest. Irreversible changes carry an approved
recovery procedure and a successful rehearsal before production execution. The protected deployment
job authenticates a retirement receipt that identifies the exact manifest, all retired releases,
the selected database target, and the successful rehearsal. The separate `contract` invocation
requires this evidence and journaled completion of preparation. Each dispatched contract step
records the accepted retirement receipt digest.

The CLI provides a read-only plan before writes. Its journal records context, migration ID, step,
script digest, release and tool versions, attempt state, and sanitized timing. A transaction
commits atomic SQL and its completed state together. Each committed data batch records its
checkpoint with the data mutation. A permanent failure keeps the last completed checkpoint.
On retry, applied steps with matching digests are skipped, incomplete data resumes at the
checkpoint, and any digest drift stops the run.

Take one PostgreSQL advisory lock for the context before reading or writing its journal. Use a
dedicated direct session for execution across transactions. A disconnected executor loses its lock
and must acquire it again and reconcile state before continuing. The deployment job owns the
connection lifetime and refuses a second owner. Contexts sharing a database can declare separate
journal schemas owned by their deployment principals. The journal binding stays fixed across releases. Nontransactional DDL is an explicit exception with
a postcondition and recovery step. For example, concurrent index creation can leave an invalid
index and requires inspection before retry. [PostgreSQL advisory locks](https://www.postgresql.org/docs/18/explicit-locking.html#ADVISORY-LOCKS) ·
[Concurrent index creation](https://www.postgresql.org/docs/18/sql-createindex.html#SQL-CREATEINDEX-CONCURRENTLY)

### Recovery and release compatibility

| Class | Required recovery evidence |
| --- | --- |
| Reversible | A reviewed down script preserves data still needed by the previous release. Rehearse with both application versions. |
| Compensating | A new, reviewed forward migration repairs state while retaining the journal and audit trail. |
| Restore-based | Rehearse backup or point-in-time recovery into a separate target, then verify data, application reads, and cutover before promotion. |
| Forward-only | Record the recovery limits and a tested forward fix. An application-only rollback is allowed only while the schema remains compatible. |

Restoring to an earlier point can discard unrelated writes. The recovery plan specifies affected
databases, the recovery point and tolerable data loss, and how to reconcile or quiesce writes
before cutover. Coordinate Admin and Catalog restore points when integration-event progress
depends on both. A successful SQL exit alone is insufficient, since the old and new applications
must read the resulting state. [PostgreSQL continuous archiving and PITR](https://www.postgresql.org/docs/18/continuous-archiving.html)

### Ownership and risk controls

| Owner | Initial script inputs and verification |
| --- | --- |
| Admin | Write model, document constraints and triggers, holds, idempotency, outbox, and Admin-to-Catalog transport. Verify payment/document guards and readable bookings. |
| Catalog | Read-model migration, media constraints, inbox/checkpoint state, and event-store schema currently initialized by the provider. Verify event replay and consumer progress. |
| Branding | Branding schema, its qualified EF history and messaging storage, plus revision bootstrap as a data step. Verify revision lineage and projection visibility. |
| Management Security | Security persistence for OIDC, tickets, and token state. Verify store availability with synthetic records and protect token values in evidence. |

The schema-owner role is available only inside the authorized deployment job. Use narrowly
granted data and verifier roles for their phases and a runtime role with ordinary read/write
permissions. Runtime identities must lack schema ownership, membership in owner roles, and
`CREATE` on application schemas. Test those capabilities with the actual PostgreSQL principals.
Use the established secret provider and keep credentials and user data out of manifest, CLI
arguments, journal, and logs. [PostgreSQL privileges](https://www.postgresql.org/docs/18/ddl-priv.html)

Script digests detect drift. Authenticity comes from review, protected release configuration, and
verification of the release artifact before execution. Arbitrary SQL cannot be classified reliably
by matching a few keywords. Treat scripts as privileged code, require explicit destructive-change
approval, bind the selected action to its reviewed recovery declaration, and enforce role scope at
the database. Limit report fields to migration identifiers, digests, counts, timing, and outcomes.

### Adoption and rehearsal

1. Validate the four design-time factories, scaffold metadata, and extract reviewed baseline SQL.
   Inventory EF history tables, provider-managed event-store objects, and existing transport objects.
2. Deliver manifest validation and plan output before writable execution. Then prove PostgreSQL
   journaling, interruption, retry, checksum drift, and advisory lock ownership with synthetic data.
3. Baseline empty and existing targets separately. Preserve existing EF history and compare claimed
   history with schema objects and drift checks before recording the governed baseline. Unknown
   history must stop for explicit reconciliation.
4. Rehearse each supported source release, including interruption at schema and data boundaries,
   old/new compatibility, performance and lock budgets, and the declared recovery path. Attach
   report digests and application verification to the rehearsal result.
5. Adopt the executor for production only after all application schemas, role grants, and rehearsal
   checks pass. Keep local Aspire initialization available as a separate developer workflow.

## Dependencies

- **Admin, Catalog, Branding, and Management Security Infrastructure**: Database contexts and migrations
- **ViajantesTurismo.ServiceDefaults**: Service discovery and telemetry
- **Entity Framework Core**: Migration execution and migration history checks
