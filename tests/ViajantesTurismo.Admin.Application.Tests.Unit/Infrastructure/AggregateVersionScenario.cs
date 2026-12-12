using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ViajantesTurismo.Admin.Application.Customers;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>Stores one tour with two bookings and one customer, and changes one part of them per save.</summary>
internal sealed class AggregateVersionScenario
{
    /// <summary>The parts of a tour that a change can touch.</summary>
    public static TheoryData<string> TourChanges { get; } = new(TourChangeSteps.Keys);

    /// <summary>The parts of a customer that a change can touch.</summary>
    public static TheoryData<string> CustomerChanges { get; } = new(CustomerChangeSteps.Keys);

    private static readonly Type[] VersionedRecords =
    [
        typeof(Tour),
        typeof(Booking),
        typeof(Customer),
        typeof(PaymentAccountRow),
        typeof(DocumentLineage),
        typeof(DocumentDraft),
        typeof(StaffDirectory),
        typeof(SubjectRequestCase),
        typeof(DocumentHoldReleaseRequest),
        typeof(BrandingRecoveryRecord),
    ];

    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly DbContextOptions<AdminWriteDbContext> options = new DbContextOptionsBuilder<AdminWriteDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString("N"), new InMemoryDatabaseRoot())
        .EnableServiceProviderCaching(false)
        .Options;

    private readonly Tour tour = EntityBuilders.BuildTour();
    private readonly Customer customer = EntityBuilders.BuildCustomer(null);

    private AggregateVersionScenario()
    {
    }

    private static Dictionary<string, Func<AdminWriteDbContext, Tour, Guid, bool>> TourChangeSteps => new()
    {
        ["name"] = static (_, tour, _) => tour.UpdateDetails(tour.Identifier, "Another name").IsSuccess,
        ["schedule"] = static (_, tour, _) => tour.UpdateSchedule(tour.Schedule.StartDate, tour.Schedule.EndDate.AddDays(1)).IsSuccess,
        ["price"] = static (_, tour, _) => tour.UpdateBasePrice(tour.Pricing.BasePrice + 1).IsSuccess,
        ["capacity"] = static (_, tour, _) => tour.UpdateCapacity(2, 5).IsSuccess,
        ["new booking"] = static (_, tour, _) => BookingTestHelpers.AddSingleCustomerBooking(tour).IsSuccess,
        ["booking status"] = static (_, tour, booking) => tour.ConfirmBooking(booking).IsSuccess,
        ["booking notes"] = static (_, tour, booking) => tour.UpdateBookingNotes(booking, "Notes").IsSuccess,
        ["booking discount"] = static (_, tour, booking) => tour.UpdateBookingDiscount(booking, DiscountType.Percentage, 10m, "Returning customer").IsSuccess,
        ["removed booking"] = static (_, tour, booking) => tour.RemoveBooking(booking).IsSuccess,
        ["payment history"] = static (context, _, booking) => context.Add(new PaymentHistoryRow { BookingId = booking, Version = 1 }).State == EntityState.Added,
    };

    private static Dictionary<string, Func<Customer, bool>> CustomerChangeSteps => new()
    {
        ["first name"] = static customer => Revise(customer, static definition => definition with { PersonalInfo = definition.PersonalInfo with { FirstName = "Another" } }),
        ["address"] = static customer => Revise(customer, static definition => definition with { Address = definition.Address with { City = "Another" } }),
        ["erasure"] = static customer => customer.Anonymize(Now).IsSuccess,
    };

    /// <summary>Stores the records.</summary>
    public static async Task<AggregateVersionScenario> Create(CancellationToken ct)
    {
        var scenario = new AggregateVersionScenario();
        BookingTestHelpers.AddSingleCustomerBooking(scenario.tour).IsSuccess.ShouldBeTrue();
        BookingTestHelpers.AddSingleCustomerBooking(scenario.tour).IsSuccess.ShouldBeTrue();
        await using var context = new AdminWriteDbContext(scenario.options);
        context.AddRange(scenario.tour, scenario.customer);
        await context.SaveEntities(ct);
        return scenario;
    }

    /// <summary>Applies each tour change in a save of its own, all in one context.</summary>
    public async Task ChangeTour(IEnumerable<string> changes, CancellationToken ct)
    {
        await using var context = new AdminWriteDbContext(options);
        var stored = await context.Tours.Include(item => item.Bookings).SingleAsync(ct);
        foreach (var change in changes)
        {
            TourChangeSteps[change](context, stored, stored.Bookings[0].Id).ShouldBeTrue();
            await context.SaveEntities(ct);
        }
    }

    /// <summary>Applies one customer change.</summary>
    public async Task ChangeCustomer(string change, CancellationToken ct)
    {
        await using var context = new AdminWriteDbContext(options);
        CustomerChangeSteps[change](await context.Customers.SingleAsync(ct)).ShouldBeTrue();
        await context.SaveEntities(ct);
    }

    /// <summary>Saves a customer change that depends on the tour, after another command changed the tour or not.</summary>
    public async Task ChangeCustomerWhileTheTourIsRequired(bool tourChanges, CancellationToken ct)
    {
        await using var context = new AdminWriteDbContext(options);
        var required = await context.Tours.SingleAsync(ct);
        CustomerChangeSteps["first name"](await context.Customers.SingleAsync(ct)).ShouldBeTrue();
        if (tourChanges)
        {
            await ChangeTour(["name"], ct);
        }

        AggregateVersions.RequireUnchanged(context.Entry(required));
        await context.SaveEntities(ct);
    }

    /// <summary>Saves a payment history in a context that never loaded the tour.</summary>
    public async Task AddHistoryWithoutItsTour(CancellationToken ct)
    {
        await using var context = new AdminWriteDbContext(options);
        context.Add(new PaymentHistoryRow { BookingId = tour.Bookings[0].Id, Version = 1 });
        await context.SaveEntities(ct);
    }

    /// <summary>Reads the stored versions of the tour and the customer.</summary>
    public async Task<(long Tour, long Customer)> ReadVersions(CancellationToken ct)
    {
        await using var context = new AdminWriteDbContext(options);
        return (await context.Tours.Select(item => item.Version).SingleAsync(ct), await context.Customers.Select(item => item.Version).SingleAsync(ct));
    }

    /// <summary>Names each foreign key that points into a versioned record from outside its own tables.</summary>
    public static IReadOnlyList<string> ReadRecordsThatReferenceAnAggregate()
    {
        using var context = new AdminWriteDbContext(new DbContextOptionsBuilder<AdminWriteDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .EnableServiceProviderCaching(false)
            .Options);
        return [.. context.Model.GetEntityTypes()
            .SelectMany(type => type.GetForeignKeys())
            .Where(key => !key.IsOwnership && VersionedRecords.Contains(key.PrincipalEntityType.ClrType))
            .Select(key => $"{key.DeclaringEntityType.ClrType.Name} of {key.PrincipalEntityType.ClrType.Name}")
            .Order(StringComparer.Ordinal)];
    }

    private static bool Revise(Customer customer, Func<CustomerDefinition, CustomerDefinition> change) =>
        customer.Revise(change(CustomerMapper.MapToDefinition(customer)), DateOnly.FromDateTime(Now.UtcDateTime)).IsSuccess;
}
