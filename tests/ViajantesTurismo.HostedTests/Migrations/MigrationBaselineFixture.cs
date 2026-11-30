using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharedKernel.Npgsql.Testing;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Management.Security;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Pairs each governed rehearsal script with its actual application DbContext.</summary>
internal static class MigrationBaselineFixture
{
    internal const string CatalogOperationsSchema = "catalog-operations-schema";
    internal const string CatalogWorkflowCorrelation = "catalog-workflow-correlation";

    /// <summary>Names the verifier probe that runs before any drift is introduced.</summary>
    internal const string UndriftedControl = "undrifted";

    private static readonly string[] AdminForwardAssets =
    [
        "admin-current-ef-schema",
        "admin-document-maintenance-scheduler",
        "admin-workflow-correlation",
        "admin-staff-directory",
        "admin-payment-approval-staff-count",
        "admin-document-hold-release-requests",
        "admin-branding-recovery-actions",
        "admin-tour-scoped-documents",
        "admin-subject-requests",
        "admin-subject-request-customer-scope",
        "admin-messaging-control-audit",
        "admin-document-disposition-history",
        "admin-document-idempotency-purge-history",
        "admin-document-revision-travelers",
        "admin-document-hold-release-request-history",
        "admin-document-finalization-history",
        "admin-subject-request-history",
    ];

    private static readonly string[] CatalogForwardAssets =
    [
        "catalog-current-ef-schema",
        CatalogOperationsSchema,
        "catalog-event-causation",
        CatalogWorkflowCorrelation,
        "catalog-gallery-access-audit",
        "catalog-photo-credits",
    ];

    /// <summary>Creates the owning design-time context at a disposable database.</summary>
    internal static DbContext CreateContext(string context, string connectionString)
    {
        DbContext database = context switch
        {
            "admin" => new AdminWriteDbContextDesignTimeFactory().CreateDbContext([]),
            "catalog" => new CatalogDbContextDesignTimeFactory().CreateDbContext([]),
            "branding" => new BrandingDbContextDesignTimeFactory().CreateDbContext([]),
            "management-security" => new ManagementSecurityDbContextFactory().CreateDbContext([]),
            _ => throw new ArgumentOutOfRangeException(nameof(context), context, "Unknown baseline context."),
        };
        database.Database.SetConnectionString(connectionString);
        return database;
    }

    /// <summary>Writes a synthetic promotion manifest that executes the repository baseline bytes.</summary>
    internal static async Task<string> WriteManifest(
        MigrationExecutionPostgreSqlScenario scope, string context, CancellationToken ct, string journalSchema = "")
    {
        var sql = await ReadScript(context, ct);
        var steps = new List<MigrationExecutionTestStep>
        {
            new("expand", sql, TimeoutSeconds: 60, LockTimeoutSeconds: 5)
        };
        var table = context == "branding" ? "__EFMigrationsHistory_Branding" : "__EFMigrationsHistory";
        var verify = $"""SELECT pg_catalog.to_regclass('public."{table}"') IS NOT NULL;""";
        if (context == "catalog")
        {
            steps.Add(new("expand", await ReadScript("catalog-event-store", ct), TimeoutSeconds: 60, LockTimeoutSeconds: 5));
            verify = """
                SELECT pg_catalog.to_regclass('public."__EFMigrationsHistory"') IS NOT NULL
                   AND pg_catalog.to_regclass('event_sourcing.events') IS NOT NULL;
                """;
        }

        steps.Add(new("verify", verify, TimeoutSeconds: 10, LockTimeoutSeconds: 5));
        return await scope.WriteManifest("baseline-" + context, steps, ct, context: context, journalSchema: journalSchema);
    }

    /// <summary>Reads the maintained PostgreSQL baseline asset included by the test host.</summary>
    internal static async Task<string> ReadScript(string asset, CancellationToken ct)
    {
        return await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "MigrationBaselines", asset + ".sql"), ct);
    }

    /// <summary>Writes the reviewed forward manifests of a context in the order its baseline README records.</summary>
    internal static async Task<(string Asset, string Path)[]> WriteForwardManifests(
        MigrationExecutionPostgreSqlScenario scope, string context, string journalSchema, CancellationToken ct)
    {
        var assets = context == "admin" ? AdminForwardAssets : CatalogForwardAssets;
        var manifests = new List<(string Asset, string Path)>();
        foreach (var asset in assets)
        {
            var expand = await ReadExpansionScript(asset, ct);
            var verify = await ReadExpansionScript(asset + "-verify", ct);
            var path = await scope.WriteManifest(asset,
                [
                    new("expand", expand, TimeoutSeconds: 60, LockTimeoutSeconds: 5),
                    new("verify", verify, TimeoutSeconds: 10, LockTimeoutSeconds: 5)
                ], ct, context: context, journalSchema: journalSchema);
            manifests.Add((asset, path));
        }

        return [.. manifests];
    }

    /// <summary>Seeds one row at the reviewed historical schema boundary.</summary>
    internal static async Task SeedPredecessor(string context, NpgsqlConnection owner, CancellationToken ct)
    {
        await using var command = context == "admin"
            ? new NpgsqlCommand("""
                INSERT INTO public."Customers" ("Id") VALUES ('51c40197-bb22-41f1-b68f-646ef84a9892');
                """, owner)
            : new NpgsqlCommand("""
                INSERT INTO public."CatalogTourReadModels" (
                    "CatalogTourId", "AdminTourId", "Identifier", "Title", "Slug", "Summary", "Description",
                    "Itinerary", "SeoTitle", "SeoDescription", "IsPublished", "PresentationPosition",
                    "PublicationPosition", "Position", "UpdatedAt")
                VALUES ('51c40197-bb22-41f1-b68f-646ef84a9892', 'b99ec6e2-7a59-435f-8536-8e3d5ea2caf8',
                    'fixture-tour', 'Passeio histórico', 'fixture-tour', 'Summary', 'Description', 'Itinerary',
                    'Title', 'Description', true, 1, 1, 1, '2026-11-19T00:00:00Z');
                """, owner);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Checks that the current schema preserves the historical row and its default values.</summary>
    internal static async Task<bool?> ReadPredecessor(string context, NpgsqlConnection owner, CancellationToken ct)
    {
        await using var command = context == "admin"
            ? new NpgsqlCommand("""
                SELECT EXISTS (
                    SELECT 1 FROM public."Customers" WHERE "Id" = '51c40197-bb22-41f1-b68f-646ef84a9892');
                """, owner)
            : new NpgsqlCommand("""
                SELECT "Title" = 'Passeio histórico' AND "GalleryCoverId" IS NULL
                    AND "GalleryPhotoIds" IS NULL AND "GalleryPosition" = 0
                FROM public."CatalogTourReadModels" WHERE "CatalogTourId" = '51c40197-bb22-41f1-b68f-646ef84a9892';
                """, owner);
        return (bool?)await command.ExecuteScalarAsync(ct);
    }

    /// <summary>Seeds Catalog intent and completion rows from before the operations migrations.</summary>
    internal static async Task SeedCatalogOperationsPredecessor(NpgsqlConnection owner, CancellationToken ct)
    {
        await using var seed = new NpgsqlCommand("""
            INSERT INTO public."CatalogGalleryPlacementIntents"
                ("Id", "CatalogTourId", "Sequence", "PhotoIds", "CanPublish", "AppendsUploadedPhoto")
            VALUES ('aaca8099-5502-472d-b6be-d431ee8e32bc', '51c40197-bb22-41f1-b68f-646ef84a9892',
                    1, '{}'::uuid[], true, false);
            INSERT INTO messaging.idempotency_keys
                ("Scope", "Key", "State", "StartedAt", "CompletedAt", "ResultFingerprint")
            VALUES ('catalog-fixture', 'event-1', 'Completed', '2026-11-19T00:00:00Z',
                    '2026-11-19T00:01:00Z', 'fixture-fingerprint');
            """, owner);
        await seed.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Checks that the new metadata tables preserve prior observations and unknown acceptance time.</summary>
    internal static async Task<bool?> ReadCatalogOperationsPredecessor(NpgsqlConnection owner, CancellationToken ct)
    {
        await using var read = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM public."CatalogGalleryPlacementIntents"
                WHERE "Id" = 'aaca8099-5502-472d-b6be-d431ee8e32bc' AND "Sequence" = 1 AND "AcceptedAtUtc" IS NULL)
                AND EXISTS (
                    SELECT 1 FROM messaging.idempotency_keys
                    WHERE "Scope" = 'catalog-fixture' AND "Key" = 'event-1' AND "State" = 'Completed'
                        AND "ResultFingerprint" = 'fixture-fingerprint')
                AND NOT EXISTS (SELECT 1 FROM messaging.integration_event_inbox_duplicates);
            """, owner);
        return (bool?)await read.ExecuteScalarAsync(ct);
    }

    /// <summary>Runs the current-schema verifier against isolated shape changes and restores each original definition.</summary>
    internal static Task<(string Drift, int ExitCode, string Error)[]> ProbeCurrentSchemaVerifier(
        MigrationExecutionPostgreSqlScenario scope, string context, string journalSchema,
        NpgsqlConnection owner, CancellationToken ct) =>
        ProbeVerifier(scope, context, journalSchema, context + "-current-ef-schema", CurrentSchemaDrifts(context), owner, ct);

    /// <summary>Checks the Catalog operations verifier against index drifts and an unrelated constraint.</summary>
    internal static Task<(string Drift, int ExitCode, string Error)[]> ProbeCatalogOperationsVerifier(
        MigrationExecutionPostgreSqlScenario scope, string journalSchema, NpgsqlConnection owner, CancellationToken ct) =>
        ProbeVerifier(scope, "catalog", journalSchema, CatalogOperationsSchema, CatalogOperationsDrifts(), owner, ct);

    private static async Task<(string Drift, int ExitCode, string Error)[]> ProbeVerifier(
        MigrationExecutionPostgreSqlScenario scope, string context, string journalSchema, string asset,
        (string Drift, Func<NpgsqlConnection, NpgsqlCommand> Change, Func<NpgsqlConnection, NpgsqlCommand> Restore)[] drifts,
        NpgsqlConnection owner, CancellationToken ct)
    {
        var verifier = await ReadExpansionScript(asset + "-verify", ct);
        var outcomes = new List<(string Drift, int ExitCode, string Error)>();
        var control = await scope.WriteManifest(asset + "-" + UndriftedControl, [new("verify", verifier)], ct,
            context: context, journalSchema: journalSchema);
        var unchanged = await scope.Run(control, ct);
        outcomes.Add((UndriftedControl, unchanged.ExitCode, unchanged.Error));
        foreach (var (drift, change, restore) in drifts)
        {
            var manifest = await scope.WriteManifest(asset + "-" + drift, [new("verify", verifier)], ct,
                context: context, journalSchema: journalSchema);
            await using var mutate = change(owner);
            await mutate.ExecuteNonQueryAsync(ct);
            try
            {
                var result = await scope.Run(manifest, ct);
                outcomes.Add((drift, result.ExitCode, result.Error));
            }
            finally
            {
                await using var undo = restore(owner);
                await undo.ExecuteNonQueryAsync(ct);
            }
        }

        return [.. outcomes];
    }

    private static (string Drift, Func<NpgsqlConnection, NpgsqlCommand> Change, Func<NpgsqlConnection, NpgsqlCommand> Restore)[]
        CatalogOperationsDrifts() =>
        [
            ("index-order", static connection => new("""
                DROP INDEX messaging."IX_integration_event_inbox_duplicates_ConsumerName_LastObserve~";
                CREATE INDEX "IX_integration_event_inbox_duplicates_ConsumerName_LastObserve~"
                    ON messaging.integration_event_inbox_duplicates ("ConsumerName", "LastObservedAt", "EventId" DESC);
                """, connection), static connection => new("""
                DROP INDEX messaging."IX_integration_event_inbox_duplicates_ConsumerName_LastObserve~";
                CREATE INDEX "IX_integration_event_inbox_duplicates_ConsumerName_LastObserve~"
                    ON messaging.integration_event_inbox_duplicates ("ConsumerName", "LastObservedAt" DESC, "EventId" DESC);
                """, connection)),
            ("deferrable-replacement", static connection => new("""
                DROP INDEX messaging."IX_integration_event_inbox_duplicates_ConsumerName_EventId";
                ALTER TABLE messaging.integration_event_inbox_duplicates
                    ADD CONSTRAINT "IX_integration_event_inbox_duplicates_ConsumerName_EventId"
                    UNIQUE ("ConsumerName", "EventId") DEFERRABLE INITIALLY IMMEDIATE;
                """, connection), static connection => new("""
                ALTER TABLE messaging.integration_event_inbox_duplicates
                    DROP CONSTRAINT "IX_integration_event_inbox_duplicates_ConsumerName_EventId";
                CREATE UNIQUE INDEX "IX_integration_event_inbox_duplicates_ConsumerName_EventId"
                    ON messaging.integration_event_inbox_duplicates ("ConsumerName", "EventId");
                """, connection)),
            ("deferrable-alternate", static connection => new("""
                ALTER TABLE messaging.integration_event_inbox_duplicates
                    ADD CONSTRAINT fixture_alternate_duplicate_arbiter
                    UNIQUE ("EventId", "ConsumerName") INCLUDE ("DuplicateCount") DEFERRABLE INITIALLY IMMEDIATE;
                """, connection), static connection => new("""
                ALTER TABLE messaging.integration_event_inbox_duplicates DROP CONSTRAINT fixture_alternate_duplicate_arbiter;
                """, connection)),
            ("deferrable-unrelated", static connection => new("""
                ALTER TABLE messaging.integration_event_inbox_duplicates
                    ADD CONSTRAINT fixture_unrelated_duplicate_arbiter
                    UNIQUE ("Scope", "Key", "LastObservedAt") DEFERRABLE INITIALLY IMMEDIATE;
                """, connection), static connection => new("""
                ALTER TABLE messaging.integration_event_inbox_duplicates DROP CONSTRAINT fixture_unrelated_duplicate_arbiter;
                """, connection))
        ];

    private static (string Drift, Func<NpgsqlConnection, NpgsqlCommand> Change, Func<NpgsqlConnection, NpgsqlCommand> Restore)[]
        CurrentSchemaDrifts(string context)
    {
        if (context == "admin")
        {
            return
            [
                ("index-order", static connection => new("""
                    DROP INDEX public."IX_PaymentAudits_TargetId_Sequence";
                    CREATE INDEX "IX_PaymentAudits_TargetId_Sequence" ON public."PaymentAudits" ("TargetId", "Sequence" DESC);
                    """, connection), static connection => new("""
                    DROP INDEX public."IX_PaymentAudits_TargetId_Sequence";
                    CREATE INDEX "IX_PaymentAudits_TargetId_Sequence" ON public."PaymentAudits" ("TargetId", "Sequence");
                    """, connection))
            ];
        }

        return
        [
            ("index-order", static connection => new("""
                DROP INDEX public."IX_CatalogGalleryPlacementIntents_CatalogTourId_Sequence";
                CREATE UNIQUE INDEX "IX_CatalogGalleryPlacementIntents_CatalogTourId_Sequence"
                    ON public."CatalogGalleryPlacementIntents" ("CatalogTourId", "Sequence" DESC);
                """, connection), static connection => new("""
                DROP INDEX public."IX_CatalogGalleryPlacementIntents_CatalogTourId_Sequence";
                CREATE UNIQUE INDEX "IX_CatalogGalleryPlacementIntents_CatalogTourId_Sequence"
                    ON public."CatalogGalleryPlacementIntents" ("CatalogTourId", "Sequence");
                """, connection)),
            ("primary-key", static connection => new("""
                ALTER TABLE public."CatalogGalleryPlacementIntents" DROP CONSTRAINT "PK_CatalogGalleryPlacementIntents";
                """, connection), static connection => new("""
                ALTER TABLE public."CatalogGalleryPlacementIntents"
                    ADD CONSTRAINT "PK_CatalogGalleryPlacementIntents" PRIMARY KEY ("Id");
                """, connection)),
            ("position-default", static connection => new("""
                ALTER TABLE public."CatalogTourReadModels" ALTER COLUMN "GalleryPosition" SET DEFAULT 1;
                """, connection), static connection => new("""
                ALTER TABLE public."CatalogTourReadModels" ALTER COLUMN "GalleryPosition" SET DEFAULT 0;
                """, connection)),
            ("append-default", static connection => new("""
                ALTER TABLE public."CatalogGalleryPlacementIntents" ALTER COLUMN "AppendsUploadedPhoto" SET DEFAULT TRUE;
                """, connection), static connection => new("""
                ALTER TABLE public."CatalogGalleryPlacementIntents" ALTER COLUMN "AppendsUploadedPhoto" SET DEFAULT FALSE;
                """, connection))
        ];
    }

    /// <summary>Writes a test manifest with the reviewed Catalog causation expansion and verification assets.</summary>
    internal static async Task<string> WriteCatalogCausationManifest(MigrationExecutionPostgreSqlScenario scope, CancellationToken ct)
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "MigrationExpansions");
        var expand = await File.ReadAllTextAsync(Path.Combine(directory, "catalog-event-causation.sql"), ct);
        var verify = await ReadCatalogCausationVerification(ct);
        return await scope.WriteManifest("catalog-event-causation",
            [new("expand", expand), new("verify", verify)], ct, journalSchema: "governed_migration_catalog");
    }

    /// <summary>Reads the maintained Catalog event causation verification asset.</summary>
    internal static Task<string> ReadCatalogCausationVerification(CancellationToken ct) =>
        File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "MigrationExpansions", "catalog-event-causation-verify.sql"), ct);

    /// <summary>Writes a test manifest for the maintained Admin scheduler assets.</summary>
    internal static async Task<string> WriteAdminSchedulerManifest(MigrationExecutionPostgreSqlScenario scope, CancellationToken ct)
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "MigrationExpansions");
        var expand = await File.ReadAllTextAsync(Path.Combine(directory, "admin-document-maintenance-scheduler.sql"), ct);
        var verify = await File.ReadAllTextAsync(Path.Combine(directory, "admin-document-maintenance-scheduler-verify.sql"), ct);
        return await scope.WriteManifest("admin-document-maintenance-scheduler",
            [new("expand", expand), new("verify", verify)], ct, context: "admin");
    }

    /// <summary>Writes a synthetic manifest using the selected owner's reviewed workflow expansion and verification.</summary>
    internal static async Task<string> WriteWorkflowCorrelationManifest(
        MigrationExecutionPostgreSqlScenario scope, string context, CancellationToken ct, string journalSchema = "")
    {
        var migrationId = context + "-workflow-correlation";
        var expand = await ReadExpansionScript(migrationId, ct);
        var verify = await ReadExpansionScript(migrationId + "-verify", ct);
        return await scope.WriteManifest(migrationId, [new("expand", expand), new("verify", verify)],
            ct, context: context, journalSchema: journalSchema);
    }

    /// <summary>Writes a synthetic Admin manifest from one maintained expansion asset and its verification asset.</summary>
    internal static async Task<string> WriteAdminExpansionManifest(
        MigrationExecutionPostgreSqlScenario scope, string asset, CancellationToken ct)
    {
        var expand = await ReadExpansionScript(asset, ct);
        var verify = await ReadExpansionScript(asset + "-verify", ct);
        return await scope.WriteManifest(asset, [new("expand", expand), new("verify", verify)], ct, context: "admin");
    }

    /// <summary>Writes a synthetic Admin manifest that runs only the maintained verification asset.</summary>
    internal static async Task<string> WriteAdminVerificationManifest(
        MigrationExecutionPostgreSqlScenario scope, string asset, CancellationToken ct)
    {
        var verify = await ReadExpansionScript(asset + "-verify", ct);
        return await scope.WriteManifest(asset + "-drift", [new("verify", verify)], ct, context: "admin");
    }

    /// <summary>Writes a synthetic Catalog manifest from one maintained expansion asset and its verification asset.</summary>
    internal static async Task<string> WriteCatalogExpansionManifest(
        MigrationExecutionPostgreSqlScenario scope, string asset, CancellationToken ct)
    {
        var expand = await ReadExpansionScript(asset, ct);
        var verify = await ReadExpansionScript(asset + "-verify", ct);
        return await scope.WriteManifest(asset, [new("expand", expand), new("verify", verify)], ct, context: "catalog");
    }

    /// <summary>Writes a synthetic Catalog manifest that runs only the maintained verification asset.</summary>
    internal static async Task<string> WriteCatalogVerificationManifest(
        MigrationExecutionPostgreSqlScenario scope, string asset, CancellationToken ct)
    {
        var verify = await ReadExpansionScript(asset + "-verify", ct);
        return await scope.WriteManifest(asset + "-drift", [new("verify", verify)], ct, context: "catalog");
    }

    /// <summary>
    /// Finds a migration by its scaffolded name, ignoring the timestamp, and the migration that precedes it in the
    /// context's history, so a re-scaffolded migration needs no rehearsal change.
    /// </summary>
    /// <param name="context">The owning design-time context.</param>
    /// <param name="name">The migration class name without its timestamp, such as <c>AddMessagingControlAudit</c>.</param>
    /// <returns>The full identifiers of the predecessor and the named migration.</returns>
    internal static (string Predecessor, string Target) FindMigration(DbContext context, string name)
    {
        ArgumentNullException.ThrowIfNull(context);
        var ids = context.GetService<IMigrationsAssembly>().Migrations.Keys.ToArray();
        var index = Array.FindIndex(ids, id => id.EndsWith("_" + name, StringComparison.Ordinal));
        if (index < 1)
        {
            throw new InvalidOperationException($"The context has no migration named {name} after an earlier migration.");
        }

        return (ids[index - 1], ids[index]);
    }

    /// <summary>Reads a maintained expansion asset copied into the test host.</summary>
    internal static Task<string> ReadExpansionScript(string asset, CancellationToken ct) =>
        File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "MigrationExpansions", asset + ".sql"), ct);

    /// <summary>
    /// Captures the structure of the application schemas of a rehearsal database from <c>pg_catalog</c>, leaving out
    /// the fixture schemas and the governed migration journal schemas.
    /// </summary>
    internal static Task<PostgreSqlCatalogSnapshot> Capture(PostgreSqlTestDatabaseLease database, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(database);
        return PostgreSqlCatalogSnapshot.Capture(database.DataSource, IsApplicationSchema, ct);
    }

    private static bool IsApplicationSchema(string name) =>
        name is not ("migration_fixture" or "branding_fixture")
        && !name.StartsWith("governed_migration", StringComparison.Ordinal);
}
