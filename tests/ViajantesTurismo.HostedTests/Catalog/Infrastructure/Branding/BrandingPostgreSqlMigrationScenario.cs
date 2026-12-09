using PostgreSqlTestDatabase = SharedKernel.Npgsql.Testing.PostgreSqlTestDatabaseLease;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.IntegrationTesting;
using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Branding.Infrastructure;

namespace ViajantesTurismo.HostedTests.Catalog.Infrastructure.Branding;

public sealed class BrandingPostgreSqlMigrationScenario(HostedTestFixture shared) : IAsyncLifetime
{
    private const string BrandingMigrationsHistoryTable = "__EFMigrationsHistory_Branding";
    private const string BrandingSettingsTableExistsCommandText = "SELECT to_regclass('branding.\"BrandingSettings\"') IS NOT NULL;";
    private const string BrandingOutboxTableExistsCommandText = "SELECT to_regclass('branding.outbox_messages') IS NOT NULL;";
    private const string BrandingTransportTableExistsCommandText = "SELECT to_regclass('branding.transport_messages') IS NOT NULL;";
    private const string SharedTransportTableExistsCommandText = "SELECT to_regclass('messaging.transport_messages') IS NOT NULL;";
    private const string PublicBrandingSettingsTableExistsCommandText = "SELECT to_regclass('public.\"BrandingSettings\"') IS NOT NULL;";
    private const string ResetBrandingTablesCommandText = """
                                                       DO $$
                                                       DECLARE
                                                           tables_to_truncate text;
                                                       BEGIN
                                                           SELECT string_agg(format('%I.%I', schemaname, tablename), ', ')
                                                           INTO tables_to_truncate
                                                           FROM pg_catalog.pg_tables
                                                           WHERE schemaname = 'branding'
                                                             AND tablename NOT LIKE '__EFMigrationsHistory%';

                                                           IF tables_to_truncate IS NOT NULL THEN
                                                               EXECUTE 'TRUNCATE TABLE ' || tables_to_truncate || ' RESTART IDENTITY CASCADE';
                                                           END IF;
                                                       END $$;
                                                       """;
    private PostgreSqlTestDatabase? _database;
    private NpgsqlDataSource? _dataSource;

    public async ValueTask InitializeAsync()
    {
        _database = await shared.Databases.Create(TestContext.Current.CancellationToken);
        _dataSource = _database.CreateDataSource("branding-migration-test");
    }

    public BrandingDbContext CreateDbContext(IInterceptor? interceptor = null)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        var services = new ServiceCollection();
        services.ConfigureIntegrationEventStorage<BrandingDbContext>(options =>
        {
            options.Schema = "messaging";
            options.OutboxSchema = "branding";
            options.TransportSchema = "messaging";
            options.ExcludeTransportFromMigrations = true;
        });
        services.AddIntegrationEventOutbox<BrandingDbContext>();
        services.AddIntegrationEventTransportStorage<BrandingDbContext>();
        using var provider = services.BuildServiceProvider();
        var configurations = provider.GetServices<IDbContextConfiguration<BrandingDbContext>>().ToArray();
        var options = new DbContextOptionsBuilder<BrandingDbContext>()
            .UseNpgsql(dataSource, providerOptions => providerOptions.MigrationsHistoryTable(BrandingMigrationsHistoryTable, schema: "public"));
        if (interceptor is not null)
        {
            options.AddInterceptors(interceptor);
        }

        return new BrandingDbContext(options.Options, configurations);
    }

    /// <summary>Creates a Branding settings store lease backed by a new database context on the scenario database.</summary>
    internal BrandingStoreLease CreateStore(IInterceptor? interceptor = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped(_ => CreateDbContext(interceptor));
        services.AddKeyedSingleton<IIntegrationEventSerializer, BrandingIntegrationEventSerializer>(typeof(BrandingDbContext));
        services.AddIntegrationEventOutbox<BrandingDbContext>();
        services.AddScoped<EfBrandingSettingsStore>();
        var provider = services.BuildServiceProvider();
        var scope = provider.CreateAsyncScope();

        return new BrandingStoreLease(provider, scope, scope.ServiceProvider.GetRequiredService<EfBrandingSettingsStore>());
    }

    /// <summary>Inserts a logo on a separate PostgreSQL connection with the specified storage timestamp.</summary>
    internal async Task InsertLogo(BrandingLogo logo, DateTimeOffset storedAt, CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var command = dataSource.CreateCommand("""
            INSERT INTO branding."BrandingLogos" ("Sha256", "ContentType", "Content", "StoredAt")
            VALUES (@sha256, @contentType, @content, @storedAt);
            """);
        command.Parameters.AddWithValue("sha256", logo.Sha256);
        command.Parameters.AddWithValue("contentType", logo.ContentType);
        command.Parameters.AddWithValue("content", logo.Content.ToArray());
        command.Parameters.AddWithValue("storedAt", storedAt);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Reads the number of stored logos from a fresh database context.</summary>
    internal async Task<int> LogoCount(CancellationToken ct)
    {
        await using var context = CreateDbContext();
        return await context.BrandingLogos.CountAsync(ct);
    }

    /// <summary>Runs a reclamation batch on its own connection and transaction.</summary>
    internal async Task<int> ReclaimLogos(DateTimeOffset cutoff, int batchSize, CancellationToken ct)
    {
        await using var context = CreateDbContext();
        return await PostgreSqlBrandingLogos.Reclaim(context, cutoff, batchSize, ct);
    }

    /// <summary>Replaces the test outbox payload directly, exercising the storage boundary.</summary>
    internal async Task ReplaceOutboxPayload(string payload, CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var command = dataSource.CreateCommand("""UPDATE branding.outbox_messages SET "Payload" = @payload;""");
        command.Parameters.AddWithValue("payload", payload);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<(long CurrentRevision, long Revisions, long OutboxMessages)> ReadRevisionCounts(CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
                              SELECT
                                  COALESCE((SELECT "SourceRevision" FROM branding."BrandingSettings"), 0),
                                  (SELECT COUNT(*) FROM branding."BrandingSettingsRevisions"),
                                  (SELECT COUNT(*) FROM branding.outbox_messages);
                              """;
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));
    }

    /// <summary>
    /// Runs the deployment bootstrap twice inside one caller-owned transaction, then commits or rolls it back.
    /// </summary>
    /// <returns>Whether the first and the second call created the initial revision.</returns>
    internal async Task<(bool First, bool Second)> BootstrapInDeploymentTransaction(bool commit, CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var first = await BrandingInfrastructureDependencyInjection.BootstrapBrandingRevisions(transaction, commandTimeoutSeconds: 30, ct);
        var second = await BrandingInfrastructureDependencyInjection.BootstrapBrandingRevisions(transaction, commandTimeoutSeconds: 30, ct);
        if (commit)
        {
            await transaction.CommitAsync(ct);
        }
        else
        {
            await transaction.RollbackAsync(ct);
        }

        return (first, second);
    }

    /// <summary>Inserts a history row that another writer would have committed for the current epoch.</summary>
    public async Task InsertCompetingRevision(long revision, CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
                              INSERT INTO branding."BrandingSettingsRevisions"
                                  ("Id", "SourceEpoch", "SourceRevision", "BrandName", "PrimaryColor", "AccentColor",
                                   "BackgroundColor", "TextColor", "HeadingFontFamily", "BodyFontFamily", "LogoUri", "CommittedAt")
                              SELECT gen_random_uuid(), "SourceEpoch", @revision, "BrandName", "PrimaryColor", "AccentColor",
                                     "BackgroundColor", "TextColor", "HeadingFontFamily", "BodyFontFamily", "LogoUri", now()
                              FROM branding."BrandingSettings";
                              """;
        command.Parameters.AddWithValue("revision", revision);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task ApplyMigrations(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
    }

    public async Task ResetSchemas(CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await PostgreSqlPublicSchemaReset.Reset(connection, ct);
        await ResetBrandingTables(connection, ct);
    }

    public async Task<bool> BrandingSettingsTableExists(CancellationToken ct)
    {
        return await BrandingSettingsTableExistsCore(ct);
    }

    public async Task<bool> PublicBrandingSettingsTableExists(CancellationToken ct)
    {
        return await PublicBrandingSettingsTableExistsCore(ct);
    }

    public async Task<bool> BrandingOutboxTableExists(CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = BrandingOutboxTableExistsCommandText;
        var result = await command.ExecuteScalarAsync(ct);
        return result is true;
    }

    public async Task<bool> BrandingTransportTableExists(CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = BrandingTransportTableExistsCommandText;
        var result = await command.ExecuteScalarAsync(ct);
        return result is true;
    }

    public async Task<bool> SharedTransportTableExists(CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SharedTransportTableExistsCommandText;
        var result = await command.ExecuteScalarAsync(ct);
        return result is true;
    }

    public async Task<string[]> GetMigrationHistory(CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"MigrationId\" FROM public.\"__EFMigrationsHistory_Branding\" ORDER BY \"MigrationId\";";
        await using var reader = await command.ExecuteReaderAsync(ct);
        var migrationHistory = new List<string>();
        while (await reader.ReadAsync(ct))
        {
            migrationHistory.Add(reader.GetString(0));
        }

        return [.. migrationHistory];
    }

    public async ValueTask DisposeAsync()
    {
        var dataSource = _dataSource;
        var database = _database;
        _dataSource = null;
        _database = null;

        if (dataSource is not null)
        {
            await dataSource.DisposeAsync();
        }

        if (database is not null)
        {
            await database.DisposeAsync();
        }
    }

    private static async Task ResetBrandingTables(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(ResetBrandingTablesCommandText, connection);
        _ = await command.ExecuteNonQueryAsync(ct);
    }

    private async Task<bool> BrandingSettingsTableExistsCore(CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = BrandingSettingsTableExistsCommandText;
        var result = await command.ExecuteScalarAsync(ct);
        return result is true;
    }

    private async Task<bool> PublicBrandingSettingsTableExistsCore(CancellationToken ct)
    {
        var dataSource = _dataSource ?? throw new InvalidOperationException("The Branding PostgreSQL migration scenario has not started.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = PublicBrandingSettingsTableExistsCommandText;
        var result = await command.ExecuteScalarAsync(ct);
        return result is true;
    }

}
