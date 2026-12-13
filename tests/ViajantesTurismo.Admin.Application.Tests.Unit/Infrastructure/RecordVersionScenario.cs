using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Customers;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>Stores one record of each kind that has parts or references another, and applies one change per save.</summary>
internal sealed class RecordVersionScenario
{
    private const string ActorId = "admin-0001";
    private const string TourRecord = "tour";
    private const string BookingRecord = "booking";
    private const string TourAndBooking = TourRecord + ", " + BookingRecord;
    private const string CustomerRecord = "customer";
    private const string DocumentRecord = "document";
    private const string StaffRecord = "staff directory";
    private const string AccountRecord = "payment account";

    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    // EF Core caches one model per context type in its services, and the model of this scenario has no outbox. With services of its own the
    // scenario does not hand that model to the other in-memory tests.
    private static readonly ServiceProvider EntityFrameworkServices = new ServiceCollection().AddEntityFrameworkInMemoryDatabase().BuildServiceProvider();

    private readonly DbContextOptions<AdminWriteDbContext> options = new DbContextOptionsBuilder<AdminWriteDbContext>()
        .UseInternalServiceProvider(EntityFrameworkServices)
        .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
        .UseRecordVersions()
        .Options;

    private RecordVersionScenario()
    {
    }

    /// <summary>Gets each change with the record whose version it raises.</summary>
    public static TheoryData<string, string> Changes { get; } = new(Steps.Keys);

    private static Dictionary<(string Record, string Change), Func<AdminWriteDbContext, bool>> Steps => new()
    {
        [(TourRecord, "name")] = static context => TourOf(context).UpdateDetails(TourOf(context).Identifier, "Another name").IsSuccess,
        [(TourRecord, "schedule")] = static context =>
            TourOf(context).UpdateSchedule(TourOf(context).Schedule.StartDate, TourOf(context).Schedule.EndDate.AddDays(1)).IsSuccess,
        [(TourRecord, "price")] = static context => TourOf(context).UpdateBasePrice(TourOf(context).Pricing.BasePrice + 1).IsSuccess,
        [(TourRecord, "capacity")] = static context => TourOf(context).UpdateCapacity(2, 5).IsSuccess,
        [(TourRecord, "new booking")] = static context => BookingTestHelpers.AddSingleCustomerBooking(TourOf(context)).IsSuccess,
        [(TourAndBooking, "booking status")] = static context => TourOf(context).ConfirmBooking(BookingIdOf(context)).IsSuccess,
        [(TourAndBooking, "booking notes")] = static context => TourOf(context).UpdateBookingNotes(BookingIdOf(context), "Notes").IsSuccess,
        [(TourAndBooking, "booking discount")] = static context =>
            TourOf(context).UpdateBookingDiscount(BookingIdOf(context), DiscountType.Percentage, 10m, "Returning customer").IsSuccess,
        [(TourRecord, "removed booking")] = static context => TourOf(context).RemoveBooking(TourOf(context).Bookings.Max(static booking => booking.Id)).IsSuccess,
        [(BookingRecord, "payment history")] = DraftSchedule,
        [(CustomerRecord, "first name")] = static context =>
            Revise(context, static definition => definition with { PersonalInfo = definition.PersonalInfo with { FirstName = "Another" } }),
        [(CustomerRecord, "address")] = static context =>
            Revise(context, static definition => definition with { Address = definition.Address with { City = "Another" } }),
        [(CustomerRecord, "erasure")] = static context => context.Customers.Local.Single().Anonymize(Now).IsSuccess,
        [(DocumentRecord, "field")] = static context =>
            LineageOf(context).UpdateField(DraftOf(context).Id, "greeting", "Dear Ana", Now.UtcDateTime, DocumentAuditTestData.CreateContext()).IsSuccess,
        [(DocumentRecord, "started review")] = static context =>
            LineageOf(context).BeginReview(DraftOf(context).Id, Now.UtcDateTime, DocumentAuditTestData.CreateContext()).IsSuccess,
        [(DocumentRecord, "new revision")] = static context =>
            LineageOf(context).CreateRevision(DraftOf(context).Id, DocumentLineageTestData.CreateContent("2"), Now.UtcDateTime, DocumentAuditTestData.CreateContext()).IsSuccess,
        [(DocumentRecord, "payment instruction")] = static context => IsAdded(context, new PaymentInstructionRow
        {
            DocumentId = DraftOf(context).Id,
            BookingId = BookingIdOf(context),
            AccountId = context.Set<PaymentAccountRow>().Local.Single().Id,
            ProtectedSnapshot = [1]
        }),
        [(DocumentRecord, "accepted review")] = static context => Audit(context, PaymentInstructionAuditOperation.ReviewAccepted),
        [(DocumentRecord, "review with requested changes")] = static context => Audit(context, PaymentInstructionAuditOperation.ReviewChangesRequested),
        [(StaffRecord, "new member")] = static context => IsAdded(
            context, StaffMember.Register(Guid.CreateVersion7(), "staff-0003", "Carla", ActorId, Now, ActiveStaff.Of([ActorId, "staff-0002"])).Value),
        [(StaffRecord, "deactivated member")] = static context => context.StaffMembers.Local.Single(static member => member.SubjectId != ActorId)
            .Deactivate(ActorId, Now.AddMinutes(1), ActiveStaff.Of([ActorId, "staff-0002"])).IsSuccess,
        [(AccountRecord, "status")] = static context =>
            (context.Set<PaymentAccountRow>().Local.Single().Status = PaymentAccountStatus.Verified) == PaymentAccountStatus.Verified,
    };

    /// <summary>Stores the records.</summary>
    public static async Task<RecordVersionScenario> Create(CancellationToken ct)
    {
        var scenario = new RecordVersionScenario();
        var tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        BookingTestHelpers.AddSingleCustomerBooking(tour).IsSuccess.ShouldBeTrue();
        BookingTestHelpers.AddSingleCustomerBooking(tour).IsSuccess.ShouldBeTrue();
        await using var context = new AdminWriteDbContext(scenario.options);
        context.AddRange(
            tour,
            EntityBuilders.BuildCustomer(null),
            DocumentLineageTestData.Create(tour.Bookings.Min(static booking => booking.Id), Now.UtcDateTime),
            new PaymentAccountRow { Id = Guid.CreateVersion7(), Version = 1, ProtectedState = [1] },
            StaffDirectory.Create(),
            StaffMember.RegisterInitial(ActorId, "Ana", Now).Value,
            StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", ActorId, Now, ActiveStaff.Of([ActorId])).Value);
        await context.SaveEntities(ct);
        return scenario;
    }

    /// <summary>Applies one change in a context that tracks every record.</summary>
    public async Task Apply(string record, string change, CancellationToken ct) => await Save(Steps[(record, change)], ct);

    /// <summary>Records a download of the document, which decides nothing about it.</summary>
    public async Task RecordDownload(CancellationToken ct) => await Save(static context => Audit(context, PaymentInstructionAuditOperation.Downloaded), ct);

    /// <summary>Reads the stored version of each record.</summary>
    public async Task<IReadOnlyDictionary<string, long>> ReadVersions(CancellationToken ct)
    {
        await using var context = new AdminWriteDbContext(options);
        return new Dictionary<string, long>
        {
            [TourRecord] = await context.Tours.Select(static tour => tour.Version).SingleAsync(ct),
            [BookingRecord] = (await context.Set<Booking>().ToListAsync(ct)).MinBy(static booking => booking.Id)!.Version,
            [CustomerRecord] = await context.Customers.Select(static customer => customer.Version).SingleAsync(ct),
            [DocumentRecord] = await context.DocumentLineages.Select(static lineage => lineage.Version).SingleAsync(ct),
            [StaffRecord] = await context.StaffDirectories.Select(static directory => directory.Version).SingleAsync(ct),
            [AccountRecord] = await context.Set<PaymentAccountRow>().Select(static account => account.Version).SingleAsync(ct),
        };
    }

    /// <summary>Names each foreign key of the model, except for those of owned tables.</summary>
    public static IReadOnlyList<string> ReadForeignKeys()
    {
        using var context = new AdminWriteDbContext(new RecordVersionScenario().options);
        return [.. context.Model.GetEntityTypes()
            .SelectMany(static type => type.GetForeignKeys())
            .Where(static key => !key.IsOwnership)
            .Select(static key => $"{key.DeclaringEntityType.ClrType.Name} of {key.PrincipalEntityType.ClrType.Name}")
            .Order(StringComparer.Ordinal)];
    }

    private async Task Save(Func<AdminWriteDbContext, bool> change, CancellationToken ct)
    {
        await using var context = new AdminWriteDbContext(options);
        await context.Tours.Include(static tour => tour.Bookings).LoadAsync(ct);
        await context.Customers.LoadAsync(ct);
        await context.DocumentLineages.Include(static lineage => lineage.Revisions).LoadAsync(ct);
        await context.StaffDirectories.LoadAsync(ct);
        await context.StaffMembers.LoadAsync(ct);
        await context.Set<PaymentAccountRow>().LoadAsync(ct);
        change(context).ShouldBeTrue();
        await context.SaveEntities(ct);
    }

    private static Tour TourOf(AdminWriteDbContext context) => context.Tours.Local.Single();

    private static Guid BookingIdOf(AdminWriteDbContext context) => TourOf(context).Bookings.Min(static booking => booking.Id);

    private static DocumentLineage LineageOf(AdminWriteDbContext context) => context.DocumentLineages.Local.Single();

    private static DocumentDraft DraftOf(AdminWriteDbContext context) => LineageOf(context).Revisions[0];

    private static bool IsAdded(AdminWriteDbContext context, object part) => context.Add(part).State == EntityState.Added;

    private static bool DraftSchedule(AdminWriteDbContext context)
    {
        using var protection = new PaymentProtection(new EphemeralDataProtectionProvider());
        var drafted = TourOf(context).DraftBookingPaymentSchedule(
            BookingIdOf(context), 0, 100m, [PaymentInstallment.Create(100m, DateOnly.FromDateTime(Now.UtcDateTime)).Value], ActorId, Now);
        new PaymentHistoryStore(context, protection).Save(TourOf(context), BookingIdOf(context));
        return drafted.IsSuccess;
    }

    private static bool Audit(AdminWriteDbContext context, PaymentInstructionAuditOperation operation)
    {
        using var protection = new PaymentProtection(new ConfigurationBuilder().Build());
        new PaymentInstructionStore(context, protection).AddAudit(BookingIdOf(context), new PaymentInstructionAuditMetadata(
            DraftOf(context).Id, 1, ActorId, Now, operation, FinancialReason.ReviewAccepted, false));
        return true;
    }

    private static bool Revise(AdminWriteDbContext context, Func<CustomerDefinition, CustomerDefinition> change)
    {
        var customer = context.Customers.Local.Single();
        return customer.Revise(change(CustomerMapper.MapToDefinition(customer)), DateOnly.FromDateTime(Now.UtcDateTime)).IsSuccess;
    }
}
