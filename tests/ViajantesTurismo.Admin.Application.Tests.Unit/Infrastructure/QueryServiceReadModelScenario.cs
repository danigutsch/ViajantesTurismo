using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>
/// Seeds aggregates through an in-memory write context and reads them back through the real query service.
/// </summary>
internal sealed class QueryServiceReadModelScenario : IAsyncDisposable
{
    private readonly AdminWriteDbContext writeContext;
    private readonly AdminReadDbContext readContext;
    private readonly PaymentProtection protection;
    private readonly QueryService queryService;

    private QueryServiceReadModelScenario()
    {
        var root = new InMemoryDatabaseRoot();
        var databaseName = Guid.CreateVersion7().ToString("N");
        // WHY: the write context has no outbox configuration here, so keep its model out of EF Core's shared
        // in-memory model cache; otherwise later in-memory tests reuse a model without the outbox.
        writeContext = new AdminWriteDbContext(new DbContextOptionsBuilder<AdminWriteDbContext>()
            .UseInMemoryDatabase(databaseName, root)
            .EnableServiceProviderCaching(false)
            .Options);
        readContext = new AdminReadDbContext(new DbContextOptionsBuilder<AdminReadDbContext>()
            .UseInMemoryDatabase(databaseName, root)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .EnableServiceProviderCaching(false)
            .Options);
        protection = new PaymentProtection(new ConfigurationBuilder().Build());
        queryService = new QueryService(readContext, new PaymentHistoryStore(writeContext, protection));
    }

    /// <summary>
    /// Gets the query service under test, backed by the in-memory read context.
    /// </summary>
    public IQueryService QueryService => queryService;

    /// <summary>Gets the real query service's document source reader.</summary>
    public IDocumentSourceQuery DocumentSources => queryService;

    /// <summary>
    /// Creates a scenario with fresh in-memory write and read contexts.
    /// </summary>
    public static QueryServiceReadModelScenario Create() => new();

    /// <summary>Persists a tour, along with every pending change.</summary>
    public async Task AddTour(Tour tour, CancellationToken ct)
    {
        writeContext.Tours.Add(tour);
        await writeContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Persists a customer, <paramref name="tour"/> and a single-customer booking, and returns the booking.
    /// </summary>
    public async Task<Booking> AddTourWithSingleBooking(Tour tour, CancellationToken ct) =>
        await AddTourWithSingleBooking(tour, persistCustomer: true, ct);

    /// <summary>Persists a tour and booking, optionally leaving its referenced customer absent.</summary>
    public async Task<Booking> AddTourWithSingleBooking(Tour tour, bool persistCustomer, CancellationToken ct)
    {
        var customer = EntityIdTestData.CreateCustomer();
        var bookingResult = BookingTestHelpers.AddSingleCustomerBooking(tour, new SingleBookingOptions(CustomerId: customer.Id));
        bookingResult.IsSuccess.ShouldBeTrue("Failed to add booking for query service setup.");
        var booking = bookingResult.Value;
        if (persistCustomer)
        {
            writeContext.Customers.Add(customer);
        }

        return await PersistBooking(tour, booking, ct);
    }

    /// <summary>Persists a double-customer booking, optionally leaving its referenced companion absent.</summary>
    public async Task<Booking> AddTourWithDoubleBooking(Tour tour, bool persistCompanion, CancellationToken ct)
    {
        var principal = EntityIdTestData.CreateCustomer();
        var companion = EntityIdTestData.CreateCustomer();
        var booking = BookingTestHelpers.AddDoubleCustomerBooking(tour, new DoubleBookingOptions(
            PrincipalCustomerId: principal.Id, CompanionCustomerId: companion.Id));
        booking.IsSuccess.ShouldBeTrue("Failed to add booking for query service setup.");
        writeContext.Customers.Add(principal);
        if (persistCompanion)
        {
            writeContext.Customers.Add(companion);
        }

        return await PersistBooking(tour, booking.Value, ct);
    }

    /// <summary>Persists a customer.</summary>
    public async Task AddCustomer(Customer customer, CancellationToken ct)
    {
        writeContext.Customers.Add(customer);
        await writeContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Saves pending changes on the write context.
    /// </summary>
    public async Task Save(CancellationToken ct) => await writeContext.SaveChangesAsync(ct);

    /// <summary>Models a historical stored booking price without invoking current domain write guards.</summary>
    private async Task<Booking> PersistBooking(Tour tour, Booking booking, CancellationToken ct)
    {
        writeContext.Tours.Add(tour);
        await writeContext.SaveChangesAsync(ct);
        return booking;
    }

    /// <summary>
    /// Disposes the read and write contexts and the payment protection.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await readContext.DisposeAsync();
        await writeContext.DisposeAsync();
        protection.Dispose();
    }
}
