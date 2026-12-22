using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.BuildingBlocks;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Domain;
using ViajantesTurismo.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>In-memory scenario that arranges and inspects database state around the development data initializer.</summary>
internal sealed class DevelopmentDataInitializerScenario : IAsyncDisposable
{
    private static readonly DateTimeOffset CurrentTime = new(2026, 7, 20, 12, 0, 0, TimeSpan.Zero);
    private readonly DevelopmentDataInitializer initializer;
    private readonly ServiceProvider provider;

    private DevelopmentDataInitializerScenario(ServiceProvider provider)
    {
        this.provider = provider;
        initializer = provider.GetRequiredService<DevelopmentDataInitializer>();
    }

    private AdminWriteDbContext DbContext => provider.GetRequiredService<AdminWriteDbContext>();

    /// <summary>Creates a scenario with an in-memory write context and a fixed clock.</summary>
    public static DevelopmentDataInitializerScenario Create()
    {
        var services = new ServiceCollection();
        services.AddDocumentWorkflowReader<AdminWriteDbContext>(DocumentArtifactBodyStorage.Configure);
        services.AddIntegrationEvents<AdminWriteDbContext>().WithOutbox();
        services.AddDbContext<AdminWriteDbContext>(options =>
        {
            options.UseInMemoryDatabase(Guid.CreateVersion7().ToString("N"));
            services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, enableDevelopmentDiagnostics: false);
            options.UseRecordVersions();
        });
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(CurrentTime));
        services.AddScoped(sp => new DevelopmentDataInitializer(
            sp.GetRequiredService<AdminWriteDbContext>(),
            sp.GetRequiredService<TimeProvider>()));

        return new DevelopmentDataInitializerScenario(services.BuildServiceProvider());
    }

    /// <summary>Runs the development data initializer.</summary>
    public async Task Initialize(CancellationToken ct) => await initializer.Initialize(ct);

    /// <summary>Adds a tour that is not part of the development seed.</summary>
    public async Task AddExistingTour(CancellationToken ct)
    {
        var tour = Tour.Create(Guid.CreateVersion7(), new TourDefinition(
            "EXIST001",
            "Existing Tour",
            new TourScheduleDefinition(DateOnly.FromDateTime(CurrentTime.UtcDateTime.AddDays(1)), DateOnly.FromDateTime(CurrentTime.UtcDateTime.AddDays(7))),
            new TourPricingDefinition(1000m, 100m, 100m, 200m, Currency.Brl),
            new TourCapacityDefinition(1, 10),
            ["Hotel"])).Value;
        DbContext.Tours.Add(tour);
        await DbContext.SaveChangesAsync(ct);
    }

    /// <summary>Removes all bookings and tours and every customer but the first, leaving a partial seed.</summary>
    public async Task KeepOnlyOneBaselineCustomer(CancellationToken ct)
    {
        var bookings = await DbContext.Set<Booking>().ToArrayAsync(ct);
        var tours = await DbContext.Tours.ToArrayAsync(ct);
        var customers = await DbContext.Customers.OrderBy(static customer => customer.Id).ToArrayAsync(ct);
        DbContext.RemoveRange(bookings);
        DbContext.RemoveRange(tours);
        DbContext.RemoveRange(customers.Skip(1));
        await DbContext.SaveChangesAsync(ct);
        DbContext.ChangeTracker.Clear();
    }

    /// <summary>Adds a customer that is not part of the development seed.</summary>
    public async Task AddUnrecognizedCustomer(CancellationToken ct)
    {
        DbContext.Customers.Add(EntityIdTestData.CreateCustomer());
        await DbContext.SaveChangesAsync(ct);
        DbContext.ChangeTracker.Clear();
    }

    /// <summary>Counts the stored tours, customers and bookings.</summary>
    public async Task<(int Tours, int Customers, int Bookings)> CountSeed(CancellationToken ct)
    {
        var tourCount = await DbContext.Tours.CountAsync(ct);
        var customerCount = await DbContext.Customers.CountAsync(ct);
        var bookingCount = await DbContext.Tours.SelectMany(tour => tour.Bookings).CountAsync(ct);
        return (tourCount, customerCount, bookingCount);
    }

    /// <summary>Counts the stored travel documents, their revisions and the document audit records.</summary>
    public async Task<(int Documents, int Revisions, int Audits)> CountDocuments(CancellationToken ct)
    {
        var documentCount = await DbContext.TravelDocuments.CountAsync(ct);
        var documentRevisionCount = await DbContext.TravelDocumentRevisions.CountAsync(ct);
        var documentAuditCount = await DbContext.DocumentAuditRecords.CountAsync(ct);
        return (documentCount, documentRevisionCount, documentAuditCount);
    }

    /// <summary>Reads every tour with its bookings, ordered by tour identifier.</summary>
    public async Task<Tour[]> ReadToursWithBookings(CancellationToken ct) =>
        await DbContext.Tours
            .Include(static tour => tour.Bookings)
            .OrderBy(static tour => tour.Identifier)
            .ToArrayAsync(ct);

    /// <summary>Removes all bookings and customers, leaving only tours.</summary>
    public async Task KeepOnlyBaselineTours(CancellationToken ct)
    {
        var bookings = await DbContext.Set<Booking>().ToArrayAsync(ct);
        var customers = await DbContext.Customers.ToArrayAsync(ct);
        DbContext.RemoveRange(bookings);
        DbContext.RemoveRange(customers);
        await DbContext.SaveChangesAsync(ct);
        DbContext.ChangeTracker.Clear();
    }

    /// <summary>Raises the base price of the first tour by one.</summary>
    public async Task AlterBaselineTourPrice(CancellationToken ct)
    {
        var tour = await DbContext.Tours.OrderBy(static item => item.Identifier).FirstAsync(ct);
        var result = tour.UpdateBasePrice(tour.Pricing.BasePrice + 1m);
        result.IsSuccess.ShouldBeTrue();
        await DbContext.SaveChangesAsync(ct);
        DbContext.ChangeTracker.Clear();
    }

    /// <summary>Removes all bookings, leaving a partial seed.</summary>
    public async Task RemoveBaselineBookings(CancellationToken ct)
    {
        var bookings = await DbContext.Set<Booking>().ToArrayAsync(ct);
        DbContext.RemoveRange(bookings);
        await DbContext.SaveChangesAsync(ct);
        DbContext.ChangeTracker.Clear();
    }

    /// <summary>Sets every booking status to pending.</summary>
    public async Task ResetBaselineBookingsToPendingCheckpoint(CancellationToken ct)
    {
        await DbContext.Tours.LoadAsync(ct);
        var bookings = await DbContext.Set<Booking>().ToArrayAsync(ct);
        foreach (var booking in bookings)
        {
            DbContext.Entry(booking)
                .Property(static item => item.Status)
                .CurrentValue = BookingStatus.Pending;
        }

        await DbContext.SaveChangesAsync(ct);
        DbContext.ChangeTracker.Clear();
    }

    /// <summary>Replaces one seeded booking with a different pending booking for the same customer.</summary>
    public async Task ReplaceBaselineBookingWithArbitraryPendingBooking(CancellationToken ct)
    {
        var tours = await DbContext.Tours
            .Include(static tour => tour.Bookings)
            .OrderBy(static tour => tour.Identifier)
            .ToArrayAsync(ct);
        var customers = await DbContext.Customers
            .OrderBy(static customer => customer.Id)
            .ToArrayAsync(ct);
        var bookingToReplace = tours[3].Bookings.ShouldHaveSingleItem(
            booking => booking.PrincipalCustomer.CustomerId == customers[9].Id);
        DbContext.Remove(bookingToReplace);
        await DbContext.SaveChangesAsync(ct);
        DbContext.ChangeTracker.Clear();

        var tour = await DbContext.Tours
            .Include(static item => item.Bookings)
            .SingleAsync(item => item.Id == tours[3].Id, ct);
        var result = tour.AddBooking(Guid.CreateVersion7(), TourBookingRequest.CreateSingle(
            customers[9].Id,
            customers[9].PhysicalInfo.BikeType,
            customers[9].AccommodationPreferences.RoomType,
            notes: "Arbitrary pending booking"), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        result.IsSuccess.ShouldBeTrue();
        await DbContext.SaveChangesAsync(ct);
        DbContext.ChangeTracker.Clear();
    }

    /// <summary>Applies a manual percentage discount to the first seeded booking.</summary>
    public async Task UpdateFirstBaselineBookingDiscount(CancellationToken ct)
    {
        var tours = await DbContext.Tours
            .Include(static tour => tour.Bookings)
            .OrderBy(static tour => tour.Identifier)
            .ToArrayAsync(ct);
        var customers = await DbContext.Customers
            .OrderBy(static customer => customer.Id)
            .ToArrayAsync(ct);
        var booking = tours[0].Bookings.ShouldHaveSingleItem(
            item => item.PrincipalCustomer.CustomerId == customers[0].Id);
        var result = tours[0].UpdateBookingDiscount(
            booking.Id,
            DiscountType.Percentage,
            10m,
            "Manual checkpoint discount");
        result.IsSuccess.ShouldBeTrue();
        await DbContext.SaveChangesAsync(ct);
        DbContext.ChangeTracker.Clear();
    }

    /// <summary>Raises the base price of the first booking by one.</summary>
    public async Task AlterPendingBookingBasePrice(CancellationToken ct)
    {
        await DbContext.Tours.LoadAsync(ct);
        var booking = await DbContext.Set<Booking>().OrderBy(static item => item.Id).FirstAsync(ct);
        DbContext.Entry(booking)
            .Property(static item => item.BasePrice)
            .CurrentValue = booking.BasePrice + 1m;
        await DbContext.SaveChangesAsync(ct);
        DbContext.ChangeTracker.Clear();
    }

    /// <summary>Reads every booking without tracking, from a cleared change tracker.</summary>
    public async Task<Booking[]> ReadBookingsWithoutTracking(CancellationToken ct)
    {
        DbContext.ChangeTracker.Clear();
        return await DbContext.Set<Booking>()
            .AsNoTracking()
            .ToArrayAsync(ct);
    }

    /// <summary>Reads every customer without tracking, ordered by id, from a cleared change tracker.</summary>
    public async Task<Customer[]> ReadCustomersWithoutTracking(CancellationToken ct)
    {
        DbContext.ChangeTracker.Clear();
        return await DbContext.Customers
            .AsNoTracking()
            .OrderBy(static customer => customer.Id)
            .ToArrayAsync(ct);
    }

    /// <summary>Returns the status, payment and discount state of every booking ordered by id.</summary>
    public async Task<(
        Guid BookingId,
        BookingStatus Status,
        PaymentStatus PaymentStatus,
        decimal AmountPaid,
        DiscountType DiscountType,
        decimal DiscountAmount,
        string? DiscountReason)[]>
        GetBookingStates(
        CancellationToken ct)
    {
        DbContext.ChangeTracker.Clear();
        var bookings = await DbContext.Set<Booking>()
            .AsNoTracking()
            .OrderBy(static booking => booking.Id)
            .ToArrayAsync(ct);

        return [.. bookings
            .Select(static booking => (
                booking.Id,
                booking.Status,
                booking.PaymentStatus,
                booking.AmountPaid,
                booking.Discount.Type,
                booking.Discount.Amount,
                booking.Discount.Reason))];
    }

    /// <summary>Returns the tour ids in ascending order.</summary>
    public async Task<Guid[]> GetTourIds(CancellationToken ct) =>
        await DbContext.Tours
            .OrderBy(static tour => tour.Id)
            .Select(static tour => tour.Id)
            .ToArrayAsync(ct);

    /// <summary>Returns the customer ids in ascending order.</summary>
    public async Task<Guid[]> GetCustomerIds(CancellationToken ct) =>
        await DbContext.Customers
            .OrderBy(static customer => customer.Id)
            .Select(static customer => customer.Id)
            .ToArrayAsync(ct);

    /// <summary>Disposes the service provider.</summary>
    public async ValueTask DisposeAsync()
    {
        await provider.DisposeAsync();
    }
}
