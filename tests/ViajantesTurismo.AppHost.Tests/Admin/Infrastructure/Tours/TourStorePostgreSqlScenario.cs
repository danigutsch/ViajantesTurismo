using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using PostgreSqlTestDatabase = SharedKernel.Npgsql.Testing.PostgreSqlTestDatabaseLease;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Idempotency.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.ConfirmBooking;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Resources;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Tours;

/// <summary>Arranges an isolated PostgreSQL database for tour store tests.</summary>
internal sealed class TourStorePostgreSqlScenario : IAsyncDisposable
{
    private readonly PostgreSqlTestDatabase database;
    private readonly string connectionString;

    private TourStorePostgreSqlScenario(PostgreSqlTestDatabase database)
    {
        this.database = database;
        connectionString = database.ConnectionString;
    }

    /// <summary>Creates a scenario over a database issued by <paramref name="fixture" />.</summary>
    public static async ValueTask<TourStorePostgreSqlScenario> Create(
        AppHostPostgreSqlFixture fixture,
        CancellationToken ct)
    {
        var database = await fixture.CreateDatabase(ct);
        return new TourStorePostgreSqlScenario(database);
    }

    /// <summary>Migrates the database and persists the tour.</summary>
    public async Task Seed(Tour tour, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(ct);
        dbContext.Tours.Add(tour);
        await dbContext.SaveEntities(ct);
    }

    /// <summary>Loads a tour by ID in a fresh context.</summary>
    public async Task<Tour?> GetById(Guid tourId, CancellationToken ct) => await Read(store => store.GetById(tourId, ct));

    /// <summary>Loads the tour that contains the booking with <paramref name="bookingId" /> in a fresh context.</summary>
    public async Task<Tour?> GetByBookingId(Guid bookingId, CancellationToken ct) => await Read(store => store.GetByBookingId(bookingId, ct));

    /// <summary>Asks the store whether a tour other than the excluded one uses the identifier.</summary>
    public async Task<bool> IdentifierExistsExcluding(string identifier, Guid excludedTourId, CancellationToken ct) =>
        await Read(store => store.IdentifierExistsExcluding(identifier, excludedTourId, ct));

    /// <summary>Exercises the transaction behavior with a confirmation and a supplied outcome after the save.</summary>
    public async Task<Result> ConfirmWithOutcome(Guid bookingId, Func<Result> afterSave, CancellationToken ct)
    {
        await using var dbContext = CreateDbContext();
        using var protection = new PaymentProtection(new ConfigurationBuilder().Build());
        using var services = new ServiceCollection().BuildServiceProvider();
        var behavior = new AdminTransactionBehavior<ConfirmBookingCommand, Result>(
            dbContext,
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AdminTransactionBehavior<ConfirmBookingCommand, Result>>.Instance);
        var store = new TourStore(dbContext, new PaymentHistoryStore(dbContext, protection));
        var handler = new ConfirmBookingCommandHandler(store, dbContext);
        var command = new ConfirmBookingCommand(bookingId);

        return await behavior.Handle(command, async () =>
        {
            var confirmation = await handler.Handle(command, ct);
            return confirmation.IsSuccess ? afterSave() : confirmation;
        }, ct);
    }

    /// <summary>Disposes the test database.</summary>
    public async ValueTask DisposeAsync() => await database.DisposeAsync();

    private async Task<T> Read<T>(Func<TourStore, Task<T>> read)
    {
        await using var dbContext = CreateDbContext();
        using var protection = new PaymentProtection(new ConfigurationBuilder().Build());
        return await read(new TourStore(dbContext, new PaymentHistoryStore(dbContext, protection)));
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
            .UseNpgsql(connectionString)
            .UseRecordVersions()
            .Options;
        return new AdminWriteDbContext(options, configurations);
    }
}
