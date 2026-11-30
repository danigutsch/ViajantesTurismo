# PostgreSQL baseline rehearsal

These baseline scripts describe fresh databases at the recorded EF migration boundaries. The
governed runner rehearses the exact script bytes on disposable PostgreSQL databases. Initialization
of a populated target requires a separate baseline operation that reconciles its history and
observed schema before recording the governed baseline.

| Asset | Owner project | Final EF migration or provider source |
| --- | --- | --- |
| `admin.sql` | `ViajantesTurismo.Admin.Infrastructure` | `20261119182941_RecordFinalizedArtifactProvenance` |
| `catalog.sql` | `ViajantesTurismo.Catalog.Infrastructure` | `20261119170602_AddCatalogMediaUploadFingerprint` |
| `branding.sql` | `ViajantesTurismo.Branding.Infrastructure` | `20261118105700_BoundBrandingLogoStorage` |
| `management-security.sql` | `ViajantesTurismo.Management.Security` | `20261111091545_InitialManagementSecurity` |
| `catalog-event-store.sql` | Catalog via the pinned PostgreSQL event-sourcing provider | `PostgreSqlEventSourcingSchema.Initialize` at SharedKernel `d1a0676a24a8c0fbe876cf0986bf9db378c6377d` |

Use the [owning design-time contexts](../../README.md#design-time-ef-core) to reproduce the four
EF scripts. From the owning project directory, pass `migrations script 0 <migration-id>`,
`--context <context>`, `--no-transactions` and `--output <file>` to the pinned `dotnet-ef` tool.
The governed runner owns the surrounding transaction. Store the output as UTF-8 without the
byte-order mark, with LF line endings and one final newline. The Catalog event-store snapshot uses
the default `event_sourcing` schema of the pinned provider. The rehearsal compares it with
initialization through that provider. Run `sha256sum --check SHA256SUMS` in this directory to check
the reviewed bytes.

The reviewed [forward assets](../../Expansions/PostgreSql/) extend these baselines.
Each expansion has a companion read-only `-verify.sql` and both files are listed in the
expansion `SHA256SUMS`.

| Owner | Governed forward order after its baseline |
| --- | --- |
| Admin | `admin-current-ef-schema`, `admin-document-maintenance-scheduler`, `admin-workflow-correlation`, `admin-staff-directory`, `admin-payment-approval-staff-count`, `admin-document-hold-release-requests`, `admin-branding-recovery-actions`, `admin-tour-scoped-documents`, `admin-subject-requests`, `admin-subject-request-customer-scope`, `admin-messaging-control-audit`, `admin-document-disposition-history`, `admin-document-idempotency-purge-history`, `admin-document-revision-travelers`, `admin-document-hold-release-request-history`, `admin-document-finalization-history`, `admin-subject-request-history` |
| Catalog | `catalog-current-ef-schema`, `catalog-operations-schema`, `catalog-event-causation`, `catalog-workflow-correlation`, `catalog-gallery-access-audit`, `catalog-photo-credits` |
| Branding | `branding-workflow-correlation` after Catalog finishes its own expansion |

The [Branding revision bootstrap](../../README.md#branding-revision-bootstrap) follows these
schema steps. The two read-only gates for its data phase are also in this directory's checksum list.

The first forward assets close the gap between each baseline and the first single-migration expansion.
Generate them like the baselines, with `migrations script <from> <to>` over the range below and the
same transaction and encoding rules.

| Asset | From | To |
| --- | --- | --- |
| `admin-current-ef-schema` | `20261119182941_RecordFinalizedArtifactProvenance` | `20261123164511_IndexPaymentAuditsByTargetAndSequence` |
| `catalog-current-ef-schema` | `20261119170602_AddCatalogMediaUploadFingerprint` | `20261123152104_AddCatalogGalleryOptionSearchUnaccent` |
| `catalog-operations-schema` | `20261123152104_AddCatalogGalleryOptionSearchUnaccent` | `20261124091141_ObserveCatalogCompletedInboxDuplicates` |

Catalog owns the shared transport table.
Branding uses its qualified EF history and a separate owner and governed journal in the Catalog
database. Admin and Management Security use separate databases. The rehearsal grants DDL to
test-owned migration principals in disposable databases. Actual release grants, provider bootstrap
data, and protected promotion are covered by the
[production adoption decision](../../../../docs/adr/20261118-governed-postgresql-migrations.md#adoption-and-rehearsal).

Run the PostgreSQL checks using the [hosted test prerequisites](../../../../tests/ViajantesTurismo.HostedTests/README.md).

```bash
dotnet test --project tests/ViajantesTurismo.HostedTests --filter-class '*MigrationBaselinePostgreSqlTests'
```

The suite checks fresh expansion, a repeated execution and EF migration history. It compares a
SharedKernel `PostgreSqlCatalogSnapshot` of the application schemas, read from `pg_catalog` (schema
names, tables, columns, constraints, indexes, triggers, views, sequences and functions), with
databases initialized by the four EF contexts and the pinned event-store initializer. It also
checks that fresh initialization fails against an already initialized Management Security database
and preserves its existing EF history.

The forward rehearsal applies each owner's order above to its governed baseline, retries every step,
and compares the resulting schema snapshot and EF history with the current Admin and Catalog
contexts. It also keeps rows seeded at the baseline boundary readable and checks that the three
range verifiers reject index, key and default drift.

```bash
dotnet test --project tests/ViajantesTurismo.HostedTests --filter-class '*MigrationCurrentSchemaPostgreSqlTests'
```
