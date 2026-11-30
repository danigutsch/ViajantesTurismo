using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Branding;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Management.Security;
using ViajantesTurismo.MigrationService;

namespace ViajantesTurismo.Admin.UnitTests.MigrationService;

/// <summary>
/// Builds a database initialization worker over in-memory stores and stubbed operations for tests.
/// </summary>
internal sealed class DatabaseInitializationWorkerHarness : IDisposable
{
    private readonly ActivitySource activitySource = new(DatabaseInitializationWorker.ActivitySourceName);
    private readonly Func<IServiceProvider, CancellationToken, Task> developmentDataOperation;
    private readonly IHostEnvironment environment;
    private readonly Func<IServiceProvider, CancellationToken, Task> migrationOperation;
    private readonly SchemaChangeOwner schemaChangeOwner;
    private readonly ServiceProvider serviceProvider;
    private readonly Func<IServiceProvider, CancellationToken, Task<IReadOnlyList<GovernedSchemaGap>>> verificationOperation;

    private DatabaseInitializationWorkerHarness(
        ServiceProvider serviceProvider,
        IHostEnvironment environment,
        Func<IServiceProvider, CancellationToken, Task> migrationOperation,
        Func<IServiceProvider, CancellationToken, Task> developmentDataOperation,
        MigrationStoreResolutionProbe? storeProbe = null,
        SchemaChangeOwner schemaChangeOwner = SchemaChangeOwner.RuntimeMigrations,
        Func<IServiceProvider, CancellationToken, Task<IReadOnlyList<GovernedSchemaGap>>>? verificationOperation = null)
    {
        this.schemaChangeOwner = schemaChangeOwner;
        this.verificationOperation = verificationOperation ?? (static (_, _) => Task.FromResult<IReadOnlyList<GovernedSchemaGap>>([]));
        this.serviceProvider = serviceProvider;
        this.environment = environment;
        this.migrationOperation = migrationOperation;
        this.developmentDataOperation = developmentDataOperation;
        StoreProbe = storeProbe;
    }

    /// <summary>
    /// Gets the probe recording which stores the default initialization resolved, or <see langword="null"/> for custom operations.
    /// </summary>
    public MigrationStoreResolutionProbe? StoreProbe
    {
        get;
    }

    /// <summary>
    /// Gets the activity source passed to workers created by this harness.
    /// </summary>
    public ActivitySource ActivitySource => activitySource;

    /// <summary>Gets the meter factory for this worker's isolated host.</summary>
    public IMeterFactory MeterFactory => serviceProvider.GetRequiredService<IMeterFactory>();

    /// <summary>
    /// Creates a production-environment harness that owns schema changes, whose migration runs <paramref name="initializationOperation"/> and development data is a no-op.
    /// </summary>
    public static DatabaseInitializationWorkerHarness Create(Func<CancellationToken, Task> initializationOperation)
    {
        return Create(
            Environments.Production,
            initializationOperation,
            static _ => Task.CompletedTask);
    }

    /// <summary>
    /// Creates a harness for <paramref name="environmentName"/> that owns schema changes, with the given migration and development data operations.
    /// </summary>
    public static DatabaseInitializationWorkerHarness Create(
        string environmentName,
        Func<CancellationToken, Task> migrationOperation,
        Func<CancellationToken, Task> developmentDataOperation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentName);
        ArgumentNullException.ThrowIfNull(migrationOperation);
        ArgumentNullException.ThrowIfNull(developmentDataOperation);

        var services = new ServiceCollection();
        services.AddMetrics();
        services.AddDbContext<CatalogDbContext>(options => options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        var environment = new TestHostEnvironment("ViajantesTurismo.MigrationService.Tests")
        {
            EnvironmentName = environmentName,
        };

        return new DatabaseInitializationWorkerHarness(
            services.BuildServiceProvider(),
            environment,
            (_, ct) => migrationOperation(ct),
            (_, ct) => developmentDataOperation(ct));
    }

    /// <summary>
    /// Creates a harness for <paramref name="environmentName"/> where the governed executor owns schema changes and the
    /// verification reports <paramref name="gaps"/>.
    /// </summary>
    public static DatabaseInitializationWorkerHarness CreateGoverned(
        string environmentName,
        IReadOnlyList<GovernedSchemaGap> gaps,
        Func<CancellationToken, Task> migrationOperation,
        Func<CancellationToken, Task> developmentDataOperation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentName);
        ArgumentNullException.ThrowIfNull(gaps);
        ArgumentNullException.ThrowIfNull(migrationOperation);
        ArgumentNullException.ThrowIfNull(developmentDataOperation);

        var services = new ServiceCollection();
        services.AddMetrics();
        var environment = new TestHostEnvironment("ViajantesTurismo.MigrationService.Tests")
        {
            EnvironmentName = environmentName,
        };

        return new DatabaseInitializationWorkerHarness(
            services.BuildServiceProvider(),
            environment,
            (_, ct) => migrationOperation(ct),
            (_, ct) => developmentDataOperation(ct),
            schemaChangeOwner: SchemaChangeOwner.GovernedExecutor,
            verificationOperation: (_, _) => Task.FromResult(gaps));
    }

    /// <summary>
    /// Creates a harness for <paramref name="environmentName"/> that uses the default initialization over in-memory stores and the default schema owner of that environment.
    /// </summary>
    public static DatabaseInitializationWorkerHarness CreateWithDefaultInitialization(string environmentName)
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        var adminDatabaseRoot = new InMemoryDatabaseRoot();
        var adminDatabaseName = Guid.NewGuid().ToString("N");
        var probe = new MigrationStoreResolutionProbe();
        var catalogOptions = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var brandingOptions = new DbContextOptionsBuilder<BrandingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var securityOptions = new DbContextOptionsBuilder<ManagementSecurityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        services.AddScoped(_ =>
        {
            probe.RecordCatalog();
            return new CatalogDbContext(catalogOptions);
        });
        services.AddScoped(_ =>
        {
            probe.RecordBranding();
            return new BrandingDbContext(brandingOptions);
        });
        services.AddScoped(_ =>
        {
            probe.RecordManagementSecurity();
            return new ManagementSecurityDbContext(securityOptions);
        });
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment("ViajantesTurismo.MigrationService.Tests")
        {
            EnvironmentName = environmentName,
        });
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSchemaChangeOwnership();
        services.AddScoped<IBrandingSettingsStore, EmptyBrandingSettingsStore>();
        services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        services.AddDbContext<AdminWriteDbContext>(options =>
        {
            options.UseInMemoryDatabase(adminDatabaseName, adminDatabaseRoot);
            services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, enableDevelopmentDiagnostics: false);
        });
        services.AddSingleton(TimeProvider.System);
        services.AddScoped(sp => new DevelopmentDataInitializer(
            sp.GetRequiredService<AdminWriteDbContext>(),
            sp.GetRequiredService<TimeProvider>()));
        var environment = services
            .Where(static descriptor => descriptor.ServiceType == typeof(IHostEnvironment))
            .Select(static descriptor => descriptor.ImplementationInstance)
            .OfType<IHostEnvironment>()
            .Single();

        return new DatabaseInitializationWorkerHarness(
            services.BuildServiceProvider(),
            environment,
            static (_, _) => Task.CompletedTask,
            static (_, _) => Task.CompletedTask,
            probe);
    }

    /// <summary>
    /// Creates a worker using the harness operations and activity source.
    /// </summary>
    public DatabaseInitializationWorker CreateWorker() => CreateWorker(NullLogger<DatabaseInitializationWorker>.Instance);

    /// <summary>
    /// Creates a worker using the harness operations and activity source that writes to <paramref name="logger"/>.
    /// </summary>
    public DatabaseInitializationWorker CreateWorker(ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return new DatabaseInitializationWorker(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            environment,
            logger,
            MeterFactory,
            schemaChangeOwner,
            migrationOperation,
            verificationOperation,
            developmentDataOperation,
            activitySource);
    }

    /// <summary>
    /// Creates a worker with the default initialization and a null logger factory.
    /// </summary>
    public DatabaseInitializationWorker CreateDefaultWorker()
    {
        return new DatabaseInitializationWorker(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            environment,
            NullLoggerFactory.Instance,
            MeterFactory,
            serviceProvider.GetRequiredService<IOptions<SchemaChangeOptions>>());
    }

    /// <summary>
    /// Creates a worker with the default initialization and <paramref name="loggerFactory"/>.
    /// </summary>
    public DatabaseInitializationWorker CreateDefaultWorker(ILoggerFactory loggerFactory)
    {
        ArgumentNullException.ThrowIfNull(loggerFactory);

        return new DatabaseInitializationWorker(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            environment,
            loggerFactory,
            MeterFactory,
            serviceProvider.GetRequiredService<IOptions<SchemaChangeOptions>>());
    }

    /// <summary>
    /// Asserts the seeded development data exists: 5 tours, 15 customers and 10 bookings.
    /// </summary>
    public async Task ShouldContainDevelopmentData(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var tourCount = await dbContext.Tours.CountAsync(ct);
        var customerCount = await dbContext.Customers.CountAsync(ct);
        var bookingCount = await dbContext.Set<Booking>().CountAsync(ct);

        tourCount.ShouldBe(5);
        customerCount.ShouldBe(15);
        bookingCount.ShouldBe(10);
    }

    /// <summary>
    /// Asserts no tours, customers or bookings exist.
    /// </summary>
    public async Task ShouldNotContainDevelopmentData(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var tourCount = await dbContext.Tours.CountAsync(ct);
        var customerCount = await dbContext.Customers.CountAsync(ct);
        var bookingCount = await dbContext.Set<Booking>().CountAsync(ct);

        tourCount.ShouldBe(0);
        customerCount.ShouldBe(0);
        bookingCount.ShouldBe(0);
    }

    /// <summary>
    /// Disposes the service provider and the activity source.
    /// </summary>
    public void Dispose()
    {
        try
        {
            serviceProvider.Dispose();
        }
        finally
        {
            activitySource.Dispose();
        }
    }
}
