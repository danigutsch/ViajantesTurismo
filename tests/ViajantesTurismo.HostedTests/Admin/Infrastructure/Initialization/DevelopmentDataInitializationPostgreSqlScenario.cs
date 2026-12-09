using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.AuditTrail;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Idempotency.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Staff;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using ViajantesTurismo.Resources;
using PostgreSqlTestDatabase = SharedKernel.Npgsql.Testing.PostgreSqlTestDatabaseLease;

namespace ViajantesTurismo.HostedTests.Admin.Infrastructure.Initialization;

/// <summary>Runs development data initialization against a real PostgreSQL database.</summary>
internal sealed class DevelopmentDataInitializationPostgreSqlScenario : IAsyncDisposable
{
    private readonly PostgreSqlTestDatabase database;
    private readonly string connectionString;

    private DevelopmentDataInitializationPostgreSqlScenario(PostgreSqlTestDatabase database)
    {
        this.database = database;
        connectionString = database.ConnectionString;
    }

    /// <summary>Creates a migrated scenario over a new fixture-issued database, disposing it if migration fails.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Failed migration setup must independently clean its database and preserve both failures.")]
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned scenario owns and disposes the fixture-issued database.")]
    public static async ValueTask<DevelopmentDataInitializationPostgreSqlScenario> Create(
        PostgreSqlTestServerFixture fixture,
        CancellationToken ct)
    {
        var database = await fixture.CreateDatabase(ct);
        var scenario = new DevelopmentDataInitializationPostgreSqlScenario(database);
        try
        {
            await scenario.MigrateToLatest(ct);
        }
        catch (Exception creationFailure)
        {
            await TestCleanup.DisposeAll(creationFailure, scenario);
            throw;
        }

        return scenario;
    }

    /// <summary>Runs the initializer with a save interceptor that fails after saving, before the commit.</summary>
    public async Task InitializeWithFailure(CancellationToken ct)
    {
        await using var provider = CreateProvider(new FailAfterSaveInterceptor());
        await using var scope = provider.CreateAsyncScope();
        var initializer = scope.ServiceProvider.GetRequiredService<DevelopmentDataInitializer>();
        await initializer.Initialize(ct);
    }

    /// <summary>Runs the initializer with a save interceptor that cancels after saving, before the commit.</summary>
    public async Task InitializeWithCancellation(CancellationToken ct)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        await using var provider = CreateProvider(new CancelAfterSaveInterceptor(cancellation));
        await using var scope = provider.CreateAsyncScope();
        var initializer = scope.ServiceProvider.GetRequiredService<DevelopmentDataInitializer>();
        await initializer.Initialize(cancellation.Token);
    }

    /// <summary>Runs the development data initializer once.</summary>
    public async Task Initialize(CancellationToken ct)
    {
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var initializer = scope.ServiceProvider.GetRequiredService<DevelopmentDataInitializer>();
        await initializer.Initialize(ct);
    }

    /// <summary>Runs the development data initializer once with the given interceptor observing its saves.</summary>
    public async Task Initialize(IInterceptor interceptor, CancellationToken ct)
    {
        await using var provider = CreateProvider(interceptor);
        await using var scope = provider.CreateAsyncScope();
        var initializer = scope.ServiceProvider.GetRequiredService<DevelopmentDataInitializer>();
        await initializer.Initialize(ct);
    }

    /// <summary>Deletes every booking, leaving the tours and customers of the checkpoint before bookings exist.</summary>
    public async Task DeleteBookings(CancellationToken ct)
    {
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        _ = await dbContext.Set<Booking>().ExecuteDeleteAsync(ct);
    }

    /// <summary>Changes the stored row of the first baseline customer in one of its tables.</summary>
    public async Task ChangeFirstBaselineCustomer(string table, string assignment, CancellationToken ct)
    {
        var sql = $"""
            UPDATE "{table}" SET {assignment}
            WHERE "CustomerId" = (SELECT "CustomerId" FROM "CustomerIdentificationInfo" ORDER BY "NationalId" LIMIT 1)
            """;
        await Execute(sql, ct);
    }

    /// <summary>Returns every stored booking to the pending state the initializer first writes.</summary>
    public async Task ReturnBookingsToPending(CancellationToken ct) =>
        await Execute("""UPDATE "Booking" SET "Status" = 'Pending'""", ct);

    /// <summary>Rewrites the notes of the booking that carries the given baseline notes.</summary>
    public async Task RewriteBookingNotes(string baselineNotes, CancellationToken ct)
    {
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var changed = await dbContext.Database.ExecuteSqlAsync(
            $"""UPDATE "Booking" SET "Notes" = 'Rewritten by staff' WHERE "Notes" = {baselineNotes}""", ct);
        changed.ShouldBe(1);
    }

    /// <summary>Counts the stored bookings in each status.</summary>
    public async ValueTask<IReadOnlyDictionary<BookingStatus, int>> CountBookingsByStatus(CancellationToken ct)
    {
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var statuses = await dbContext.Set<Booking>().AsNoTracking().Select(booking => booking.Status).ToListAsync(ct);
        return statuses.GroupBy(status => status).ToDictionary(group => group.Key, group => group.Count());
    }

    /// <summary>Runs two initializers at once, holding both at the save barrier before letting them proceed.</summary>
    public async Task InitializeConcurrently(CancellationToken ct)
    {
        var barrier = new ConcurrentInitializationSaveBarrierInterceptor();
        await using var firstProvider = CreateProvider(barrier);
        await using var secondProvider = CreateProvider(barrier);
        await using var firstScope = firstProvider.CreateAsyncScope();
        await using var secondScope = secondProvider.CreateAsyncScope();
        var firstInitializer = firstScope.ServiceProvider.GetRequiredService<DevelopmentDataInitializer>();
        var secondInitializer = secondScope.ServiceProvider.GetRequiredService<DevelopmentDataInitializer>();

        var firstInitialization = firstInitializer.Initialize(ct);
        var secondInitialization = secondInitializer.Initialize(ct);
        await barrier.BothSaving.WaitAsync(ct);
        barrier.Release();
        await Task.WhenAll(firstInitialization, secondInitialization);
    }

    /// <summary>Counts the stored tours, customers, bookings and outbox messages.</summary>
    public async ValueTask<(int Tours, int Customers, int Bookings, int Outbox)> CountData(CancellationToken ct)
    {
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var tours = await dbContext.Tours.CountAsync(ct);
        var customers = await dbContext.Customers.CountAsync(ct);
        var bookings = await dbContext.Set<Booking>().CountAsync(ct);
        var outbox = await dbContext.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*)::int AS \"Value\" FROM messaging.outbox_messages")
            .SingleAsync(ct);

        return (tours, customers, bookings, outbox);
    }

    /// <summary>Disposes the fixture-issued database.</summary>
    public async ValueTask DisposeAsync() => await database.DisposeAsync();

    private async Task Execute(string sql, CancellationToken ct)
    {
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var changed = await dbContext.Database.ExecuteSqlRawAsync(sql, ct);
        changed.ShouldBeGreaterThan(0);
    }

    private async Task MigrateToLatest(CancellationToken ct)
    {
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        await dbContext.Database.MigrateAsync(ct);
    }

    private ServiceProvider CreateProvider(IInterceptor? interceptor = null)
    {
        var services = new ServiceCollection();
        InfrastructureDependencyInjection.AddAdminTourIntegrationEventContracts(services);
        services.AddSingleton<IAuditTrailSink<DocumentAuditRecord>, DocumentAuditTrailSink>();
        services.AddSingleton<IAuditTrailSink<TourRetirementAuditRecord>, TourRetirementAuditTrailSink>();
        services.AddSingleton<IAuditTrailSink<StaffDirectoryAuditRecord>, StaffDirectoryAuditTrailSink>();
        services.AddSingleton<IAuditTrailSink<SubjectRequestAuditRecord>, SubjectRequestAuditTrailSink>();
        services.AddDomainEventProcessing();
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIdempotencyStore<AdminWriteDbContext>();
        services.AddAdminDispositionHolds();
        services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        services.AddPostgreSqlIntegrationEventTransportProducer<AdminWriteDbContext>(IntegrationEventConsumerNames.Catalog);
        services.AddDbContext<AdminWriteDbContext>((_, options) =>
        {
            options.UseNpgsql(connectionString);
            services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, enableDevelopmentDiagnostics: false);
            if (interceptor is not null)
            {
                options.AddInterceptors(interceptor);
            }
        });
        services.AddScoped(serviceProvider => new DevelopmentDataInitializer(
            serviceProvider.GetRequiredService<AdminWriteDbContext>(),
            serviceProvider.GetRequiredService<TimeProvider>()));

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }
}
