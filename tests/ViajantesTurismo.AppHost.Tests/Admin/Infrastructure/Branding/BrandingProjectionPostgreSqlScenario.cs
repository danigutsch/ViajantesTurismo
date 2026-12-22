using SharedKernel.Branding.Projection;
using PostgreSqlTestDatabase = SharedKernel.Npgsql.Testing.PostgreSqlTestDatabaseLease;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Idempotency.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using SharedKernel.Branding.IntegrationEvents;
using ViajantesTurismo.Resources;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Branding;

/// <summary>Runs the Admin Branding projection store against a migrated PostgreSQL database.</summary>
internal sealed class BrandingProjectionPostgreSqlScenario : IAsyncDisposable
{
    private readonly PostgreSqlTestDatabase database;
    private readonly List<AdminWriteDbContext> contexts = [];

    private bool ownsDatabase;

    private BrandingProjectionPostgreSqlScenario(PostgreSqlTestDatabase database)
    {
        this.database = database;
    }

    /// <summary>Migrates a test-owned database and returns a scenario over it.</summary>
    public static async ValueTask<BrandingProjectionPostgreSqlScenario> Create(PostgreSqlTestDatabase database, CancellationToken ct)
    {
        var scenario = new BrandingProjectionPostgreSqlScenario(database);
        await using var dbContext = scenario.CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
        return scenario;
    }

    /// <summary>Starts from a new, migrated database that the scenario owns and drops.</summary>
    public static async ValueTask<BrandingProjectionPostgreSqlScenario> OnNewDatabase(AppHostPostgreSqlFixture fixture, CancellationToken ct)
    {
        var database = await fixture.CreateDatabase(ct);
        try
        {
            var scenario = await Create(database, ct);
            scenario.ownsDatabase = true;
            return scenario;
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }
    }

    /// <summary>Starting state: a new database whose projection applied revision 1 under the brand name "First".</summary>
    public static async ValueTask<BrandingProjectionPostgreSqlScenario> AtFirstRevision(AppHostPostgreSqlFixture fixture, CancellationToken ct)
    {
        var scenario = await OnNewDatabase(fixture, ct);
        try
        {
            await scenario.Apply(BrandingProjectionTestEvents.Create(revision: 1, brandName: "First"), ct);
            return scenario;
        }
        catch
        {
            await scenario.DisposeAsync();
            throw;
        }
    }

    /// <summary>Stages the change of the projection and the inbox entry that records <paramref name="integrationEvent"/> as applied, without saving.</summary>
    public static void StageApplied(IBrandingProjectionStore store, BrandingSettingsChangedIntegrationEvent integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(integrationEvent);

        store.Replace(BrandingProjectionState.From(integrationEvent));
        store.Record(new BrandingInboxEntry(
            integrationEvent.EventId,
            integrationEvent.SourceEpoch,
            integrationEvent.SourceRevision,
            BrandingInboxOutcome.Applied,
            null,
            integrationEvent.OccurredAt));
    }

    /// <summary>Creates a projection store with its own unit of work, like one worker delivery.</summary>
    public IBrandingProjectionStore CreateStore()
    {
        var dbContext = CreateDbContext();
        contexts.Add(dbContext);
        return BrandingProjectionStores.Create(dbContext);
    }

    /// <summary>Applies a branding settings event through the projection applier over a fresh store.</summary>
    public async Task Apply(BrandingSettingsChangedIntegrationEvent integrationEvent, CancellationToken ct) =>
        await new BrandingProjectionApplier(CreateStore(), TimeProvider.System).Apply(integrationEvent, ct);

    /// <summary>Creates a recovery service over a fresh projection store.</summary>
    public BrandingProjectionRecoveryService CreateRecoveryService() => new(CreateStore(), TimeProvider.System);

    /// <summary>Reads the recovery status and recovery audit entry count straight from PostgreSQL.</summary>
    public async Task<(string Status, long AuditEntries)> ReadRecovery(CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(database.ConnectionString);
        await using var command = dataSource.CreateCommand("""
                                                           SELECT "Status",
                                                                  (SELECT COUNT(*) FROM branding_projection.recovery_audit)
                                                           FROM branding_projection.recovery;
                                                           """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return (reader.GetString(0), reader.GetInt64(1));
    }

    /// <summary>Reads the projected source revision, brand name and inbox message count straight from PostgreSQL.</summary>
    public async Task<(long Revision, string BrandName, long InboxMessages)> Read(CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(database.ConnectionString);
        await using var command = dataSource.CreateCommand("""
                                                           SELECT "SourceRevision", "BrandName",
                                                                  (SELECT COUNT(*) FROM branding_projection.inbox_messages)
                                                           FROM branding_projection.settings;
                                                           """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return (reader.GetInt64(0), reader.GetString(1), reader.GetInt64(2));
    }

    /// <summary>Disposes every database context created by this scenario.</summary>
    public async ValueTask DisposeAsync()
    {
        foreach (var dbContext in contexts)
        {
            await dbContext.DisposeAsync();
        }

        if (ownsDatabase)
        {
            await database.DisposeAsync();
        }
    }

    private AdminWriteDbContext CreateDbContext()
    {
        var services = new ServiceCollection();
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIdempotencyStore<AdminWriteDbContext>();
        services.AddAdminDispositionHolds();
        services.AddDocumentPersistence();
        services.AddBrandingProjectionPersistence();
        services.AddIntegrationEvents<AdminWriteDbContext>()
            .WithOutbox()
            .WithPostgreSqlTransportProducer(IntegrationEventConsumerNames.Catalog);
        using var provider = services.BuildServiceProvider();
        var configurations = provider.GetServices<IDbContextConfiguration<AdminWriteDbContext>>().ToArray();
        var options = new DbContextOptionsBuilder<AdminWriteDbContext>()
            .UseNpgsql(database.ConnectionString)
            .UseRecordVersions()
            .Options;
        return new AdminWriteDbContext(options, configurations);
    }
}
