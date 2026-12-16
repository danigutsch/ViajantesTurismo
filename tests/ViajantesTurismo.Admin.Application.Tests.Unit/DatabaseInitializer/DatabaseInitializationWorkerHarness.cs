using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Hosting;
using SharedKernel.Branding;
using SharedKernel.Branding.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.DatabaseInitializer;
using ViajantesTurismo.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.DatabaseInitializer;

/// <summary>
/// Builds a database initialization worker over in-memory stores and stubbed operations for tests.
/// </summary>
internal sealed class DatabaseInitializationWorkerHarness : IDisposable
{
    private readonly ActivitySource activitySource = new(DatabaseInitializationWorker.ActivitySourceName);
    private readonly Func<IServiceProvider, CancellationToken, Task> developmentDataOperation;
    private readonly IHostEnvironment environment;
    private readonly Func<IServiceProvider, CancellationToken, Task> bootstrapOperation;
    private readonly ServiceProvider serviceProvider;

    private DatabaseInitializationWorkerHarness(
        ServiceProvider serviceProvider,
        IHostEnvironment environment,
        Func<IServiceProvider, CancellationToken, Task> bootstrapOperation,
        Func<IServiceProvider, CancellationToken, Task> developmentDataOperation)
    {
        this.serviceProvider = serviceProvider;
        this.environment = environment;
        this.bootstrapOperation = bootstrapOperation;
        this.developmentDataOperation = developmentDataOperation;
    }

    /// <summary>
    /// Gets the activity source passed to workers created by this harness.
    /// </summary>
    public ActivitySource ActivitySource => activitySource;

    /// <summary>Gets the meter factory for this worker's isolated host.</summary>
    public IMeterFactory MeterFactory => serviceProvider.GetRequiredService<IMeterFactory>();

    /// <summary>
    /// Creates a production-environment harness whose bootstrap runs <paramref name="initializationOperation"/> and development data is a no-op.
    /// </summary>
    public static DatabaseInitializationWorkerHarness Create(Func<CancellationToken, Task> initializationOperation)
    {
        return Create(
            Environments.Production,
            initializationOperation,
            static _ => Task.CompletedTask);
    }

    /// <summary>
    /// Creates a harness for <paramref name="environmentName"/> with the given bootstrap and development data operations.
    /// </summary>
    public static DatabaseInitializationWorkerHarness Create(
        string environmentName,
        Func<CancellationToken, Task> bootstrapOperation,
        Func<CancellationToken, Task> developmentDataOperation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentName);
        ArgumentNullException.ThrowIfNull(bootstrapOperation);
        ArgumentNullException.ThrowIfNull(developmentDataOperation);

        var services = new ServiceCollection();
        services.AddMetrics();
        var environment = new TestHostEnvironment("ViajantesTurismo.DatabaseInitializer.Tests")
        {
            EnvironmentName = environmentName,
        };

        return new DatabaseInitializationWorkerHarness(
            services.BuildServiceProvider(),
            environment,
            (_, ct) => bootstrapOperation(ct),
            (_, ct) => developmentDataOperation(ct));
    }

    /// <summary>
    /// Creates a harness for <paramref name="environmentName"/> that uses the default initialization over in-memory stores.
    /// </summary>
    public static DatabaseInitializationWorkerHarness CreateWithDefaultInitialization(string environmentName)
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        var adminDatabaseRoot = new InMemoryDatabaseRoot();
        var adminDatabaseName = Guid.NewGuid().ToString("N");
        var brandingDatabaseRoot = new InMemoryDatabaseRoot();
        var brandingDatabaseName = Guid.NewGuid().ToString("N");
        services.AddDbContext<BrandingDbContext>(options => options.UseInMemoryDatabase(brandingDatabaseName, brandingDatabaseRoot));
        services.AddIntegrationEvents<BrandingDbContext>()
            .WithStorage(BrandingInfrastructureDependencyInjection.ConfigureBrandingIntegrationEventStorage)
            .WithOutbox();
        services.AddBrandingStore<BrandingDbContext>(BrandingDefaults.CreateStoreOptions());
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment("ViajantesTurismo.DatabaseInitializer.Tests")
        {
            EnvironmentName = environmentName,
        });
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddDocumentWorkflowReader<AdminWriteDbContext>(DocumentArtifactBodyStorage.Configure);
        services.AddIntegrationEvents<AdminWriteDbContext>().WithOutbox();
        services.AddDbContext<AdminWriteDbContext>(options =>
        {
            options.UseInMemoryDatabase(adminDatabaseName, adminDatabaseRoot);
            services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, enableDevelopmentDiagnostics: false);
            options.UseRecordVersions();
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
            static (_, _) => Task.CompletedTask);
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
            bootstrapOperation,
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
            MeterFactory);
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
            MeterFactory);
    }

    /// <summary>Reads the number of the Branding revision the worker left behind, or 0 when there is none.</summary>
    public async Task<long> CurrentBrandingRevision(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var snapshot = await scope.ServiceProvider.GetRequiredService<IBrandingSettingsRevisionStore>().GetCurrent(ct);
        return snapshot?.SourceRevision ?? 0;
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
