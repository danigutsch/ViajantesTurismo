using SharedKernel.DispositionHold;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.CreateBooking;
using ViajantesTurismo.Admin.Application.Customers.CreateCustomer;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Application.Tours.CreateTour;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Creation;

/// <summary>Sends create commands through the real mediator, transaction and stores on PostgreSQL, more than once with one identifier.</summary>
internal sealed class RepeatedCreateScenario : IAsyncDisposable
{
    /// <summary>The records whose create can race with its own repeat.</summary>
    public const string Tour = "tour";

    /// <inheritdoc cref="Tour" />
    public const string Customer = "customer";

    /// <inheritdoc cref="Tour" />
    public const string StaffMember = "staff-member";

    /// <inheritdoc cref="Tour" />
    public const string SubjectRequest = "subject-request";

    /// <inheritdoc cref="Tour" />
    public const string DocumentHold = "document-hold";

    private readonly PostgreSqlDocumentStoreScenario database;
    private readonly SubjectRequestPostgreSqlSession session;
    private readonly Guid customerId;
    private readonly Guid documentId;

    private RepeatedCreateScenario(PostgreSqlDocumentStoreScenario database, SubjectRequestPostgreSqlSession session, Guid customerId, Guid documentId)
    {
        this.database = database;
        this.session = session;
        this.customerId = customerId;
        this.documentId = documentId;
    }

    /// <summary>Creates a migrated database with one stored customer and one stored document.</summary>
    public static async Task<RepeatedCreateScenario> Create(PostgreSqlTestServerFixture fixture, CancellationToken ct)
    {
        var database = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var (_, customerId, _) = await database.SeedConfirmedDoubleBooking(TimeProvider.System.GetUtcNow().UtcDateTime, ct);
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(TimeProvider.System.GetUtcNow().UtcDateTime);
        await database.Seed(lineage);
        return new RepeatedCreateScenario(
            database, SubjectRequestPostgreSqlSession.Create(database.ConnectionString), customerId, lineage.Revisions.ShouldHaveSingleItem().Id);
    }

    /// <summary>Creates a record with the identifier and returns the error, or null when it was created.</summary>
    public async Task<ResultError?> CreateRecord(string record, Guid id, CancellationToken ct) => record switch
    {
        Tour => (await session.Send(CreateTourCommand(id, "repeated-tour"), ct)).ErrorDetails,
        Customer => (await session.Send(CreateCustomerCommand(id), ct)).ErrorDetails,
        StaffMember => (await session.Send(new RegisterStaffMemberCommand(id, "repeated-staff", "Repeated", "admin-1"), ct)).ErrorDetails,
        SubjectRequest => (await session.Send(new OpenSubjectRequestCommand(CreateSubjectRequest(id), "admin-1"), ct)).ErrorDetails,
        DocumentHold => (await session.Send(CreatePlaceHoldCommand(id), ct)).ErrorDetails,
        _ => throw new ArgumentOutOfRangeException(nameof(record), record, "Unknown record."),
    };

    /// <summary>Sends two creates with one identifier, both past their existence check before either inserts.</summary>
    public async Task<ResultError?[]> RaceCreates(string record, Guid id, CancellationToken ct)
    {
        await using var inserts = await TableInsertLock.Take(
            database.ConnectionString, """ "Tours", "Customers", staff.members, privacy.subject_requests, disposition_hold.holds """, ct);
        var first = CreateRecord(record, id, ct);
        var second = CreateRecord(record, id, ct);
        await inserts.WaitForWaiters(2, ct);
        await inserts.Commit(ct);
        return await Task.WhenAll(first, second);
    }

    /// <summary>Creates two tours and books the stored customer on each of them with one booking identifier.</summary>
    public async Task<ResultError?[]> BookTwoToursWithOneIdentifier(Guid bookingId, CancellationToken ct)
    {
        var errors = new List<ResultError?>();
        foreach (var identifier in (string[])["first-tour", "second-tour"])
        {
            var tourId = Guid.CreateVersion7();
            (await session.Send(CreateTourCommand(tourId, identifier), ct)).IsSuccess.ShouldBeTrue();
            var booked = await session.Send(new CreateBookingCommand(
                bookingId, tourId, customerId, BikeTypeDto.Regular, null, null, RoomTypeDto.DoubleOccupancy, DiscountTypeDto.None, 0m, null, null), ct);
            errors.Add(booked.ErrorDetails);
        }

        return [.. errors];
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await session.DisposeAsync();
        await database.DisposeAsync();
    }

    private static CreateTourCommand CreateTourCommand(Guid id, string identifier) => new(
        id, identifier, identifier, new DateOnly(2030, 3, 10), new DateOnly(2030, 3, 20), 1_500m, 250m, 100m, 180m, "EUR", ["Guide"], 1, 12);

    private static CreateCustomerCommand CreateCustomerCommand(Guid id)
    {
        var dto = DtoBuilders.BuildCreateCustomerDto(email: "repeated@example.com");
        return new CreateCustomerCommand(
            id, dto.PersonalInfo, dto.IdentificationInfo, dto.ContactInfo, dto.Address, dto.PhysicalInfo,
            dto.AccommodationPreferences, dto.EmergencyContact, dto.MedicalInfo);
    }

    private PlaceDocumentHoldCommand CreatePlaceHoldCommand(Guid id) => new(
        documentId, id, HoldBasis.LegalClaim, "purpose.claim-001", "authority:case-0001", TimeProvider.System.GetUtcNow().AddDays(90), null,
        DocumentDraftInfrastructureTestData.CreateAuditContext());

    private CreateSubjectRequestDto CreateSubjectRequest(Guid id) => new()
    {
        Id = id,
        Kind = ContractConstants.SubjectRequestKindAccess,
        SubjectCustomerId = customerId,
        CaseReference = "case-repeated",
        ReceivedAt = TimeProvider.System.GetUtcNow().AddDays(-1),
    };
}
