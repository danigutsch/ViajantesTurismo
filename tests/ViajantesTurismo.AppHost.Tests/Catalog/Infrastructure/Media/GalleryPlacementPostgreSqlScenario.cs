using Npgsql;
using SharedKernel.MalwareScanning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.ObjectStorage;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure.Media;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Media;

/// <summary>Gallery placement scenario backed by a leased PostgreSQL test database.</summary>
internal sealed class GalleryPlacementPostgreSqlScenario : IAsyncDisposable
{
    private readonly SharedKernel.Npgsql.Testing.PostgreSqlTestDatabaseLease app;
    private readonly string connectionString;
    private readonly ServiceProvider serviceProvider;

    private GalleryPlacementPostgreSqlScenario(SharedKernel.Npgsql.Testing.PostgreSqlTestDatabaseLease app, string connectionString, ServiceProvider serviceProvider)
    {
        this.app = app;
        this.connectionString = connectionString;
        this.serviceProvider = serviceProvider;
    }

    /// <summary>Leases a test database and builds the scenario with the integration event services registered.</summary>
    public static async ValueTask<GalleryPlacementPostgreSqlScenario> Create(HostedTestFixture shared, CancellationToken ct)
    {
        var app = await shared.Databases.Create(ct);
        var connectionString = app.ConnectionString;
        var services = new ServiceCollection();
        services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(connectionString).UseRecordVersions());
        services.AddCatalogApplication();
        services.AddIntegrationEvents<CatalogDbContext>()
            .WithOutbox()
            .WithTransportStorage();
        CatalogIntegrationEventInbox.Register(services);
        var serviceProvider = services.BuildServiceProvider();

        return new GalleryPlacementPostgreSqlScenario(app, connectionString, serviceProvider);
    }

    /// <summary>Starts from a leased test database with every Catalog migration applied.</summary>
    public static async ValueTask<GalleryPlacementPostgreSqlScenario> Migrated(HostedTestFixture shared, CancellationToken ct)
    {
        var scenario = await Create(shared, ct);
        try
        {
            await scenario.MigrateToLatest(ct);
            return scenario;
        }
        catch
        {
            await scenario.DisposeAsync();
            throw;
        }
    }

    /// <summary>Gets the connection string of the scenario database.</summary>
    public string ConnectionString => connectionString;

    /// <summary>Gets the data source of the scenario database.</summary>
    public NpgsqlDataSource DataSource => app.DataSource;

    /// <summary>Creates a Catalog database context on the scenario database.</summary>
    public CatalogDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql(connectionString)
            .UseRecordVersions()
            .Options;

        var configurations = serviceProvider.GetServices<IDbContextConfiguration<CatalogDbContext>>().ToArray();
        return new CatalogDbContext(options, configurations);
    }

    /// <summary>Runs the upload intake in a fresh Catalog context with the durable outbox.</summary>
    public async ValueTask<Result<MediaImageUploadIntakeResult>> AcceptUpload(
        MediaImageUploadIntakeRequest request, IMalwareScanner scanner, IObjectStore objects, CancellationToken ct,
        MediaUploadValidationOptions? validationOptions = null)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        var options = validationOptions ?? new MediaUploadValidationOptions();
        var intake = new MediaImageUploadIntake(
            new MediaUploadValidator(options),
            scanner,
            objects,
            new EfPublicMediaImageStore(context),
            scope.ServiceProvider.GetRequiredService<IIntegrationEventOutbox>(),
            Options.Create(options),
            NullLogger<MediaImageUploadIntake>.Instance,
            TimeProvider.System);

        return await intake.Accept(request, ct);
    }

    /// <summary>Reads the number of durable image and integration outbox records.</summary>
    public async ValueTask<(int Images, long Events)> ReadUploadCounts(CancellationToken ct)
    {
        await using var context = CreateDbContext();
        return (
            await context.PublicMediaImages.CountAsync(ct),
            await context.Database.SqlQueryRaw<long>("SELECT COUNT(*) AS \"Value\" FROM messaging.outbox_messages").SingleAsync(ct));
    }

    /// <summary>Applies all pending Catalog migrations to the scenario database.</summary>
    public async ValueTask MigrateToLatest(CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
    }

    /// <summary>Disposes the service provider and the database lease.</summary>
    public async ValueTask DisposeAsync()
    {
        await serviceProvider.DisposeAsync();
        await app.DisposeAsync();
    }
}
