using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SharedKernel.Npgsql.Testing;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Management.Security;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Pairs each governed rehearsal script with its actual application DbContext.</summary>
internal static class MigrationBaselineFixture
{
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
