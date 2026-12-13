using Microsoft.EntityFrameworkCore;
using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

/// <summary>
/// Wires the restore replay target to an in-memory Admin write context and an in-memory hold store.
/// </summary>
internal sealed class DocumentRestoreReplayTargetScenario : IAsyncDisposable
{
    private readonly AdminWriteDbContextTestScope scope;
    private readonly InMemoryDispositionHoldStore holds = new();
    private readonly FakeCustomerStore customers = new();
    private readonly FakeTourStore tours = new();

    private DocumentRestoreReplayTargetScenario()
    {
        scope = DocumentAuditTrailSinkTestData.CreateContext();
        Target = new DocumentRestoreReplayTarget(scope.DbContext, holds, customers, tours);
    }

    /// <summary>Gets the fixed UTC time the scenario's holds and revisions use.</summary>
    public static DateTimeOffset Now { get; } = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Gets the target under test.</summary>
    public DocumentRestoreReplayTarget Target
    {
        get;
    }

    /// <summary>Gets whether the write context tracks any hold.</summary>
    public bool TracksAnyHold => scope.DbContext.ChangeTracker.Entries<Hold>().Any();

    /// <summary>Gets the release requests the write context tracks, restored or loaded.</summary>
    public IReadOnlyList<DocumentHoldReleaseRequest> TrackedRequests =>
        [.. scope.DbContext.ChangeTracker.Entries<DocumentHoldReleaseRequest>().Select(entry => entry.Entity)];

    /// <summary>Creates the recorded proposal of a release request for <paramref name="hold" />.</summary>
    public static DocumentHoldReleaseProposal ProposalFor(Hold hold) =>
        new(Guid.CreateVersion7(), hold.Id, Guid.CreateVersion7(), "actor-0001", "reason.case-closed", Now.AddHours(1), 2);

    /// <summary>Creates a scenario with an empty restored database and hold store.</summary>
    public static DocumentRestoreReplayTargetScenario Create() => new();

    /// <summary>Stores an active hold on <paramref name="lineageId" /> and returns it.</summary>
    public Hold AddHold(Guid lineageId)
    {
        var hold = Hold.Place(
            Guid.CreateVersion7(),
            DocumentHoldScopes.ForLineage(lineageId),
            HoldBasis.LegalClaim,
            "purpose.claim-001",
            "authority:case-0001",
            "actor-0001",
            Now,
            Now,
            Now.AddDays(90));
        holds.Holds.Add(hold);
        return hold;
    }

    /// <summary>Stores a synthetic customer in the restored database and returns it.</summary>
    public Customer AddCustomer()
    {
        var customer = EntityBuilders.BuildCustomer(null);
        customers.Seed(customer);
        return customer;
    }

    /// <summary>
    /// Stores a tour with one completed, discounted booking and returns it. The notes become the staff notes and the
    /// discount reason; without notes the booking keeps its discount but carries no staff text, as after an erasure.
    /// </summary>
    public Booking AddCompletedBooking(string? notes)
    {
        var tour = EntityBuilders.BuildTour();
        var booking = tour.AddBooking(
            Guid.CreateVersion7(),
            TourBookingRequest.CreateSingle(
                Guid.CreateVersion7(),
                BikeType.Regular,
                RoomType.DoubleOccupancy,
                BookingDiscountDefinition.Percentage(10m, notes ?? "Erased discount reason")),
            Now.UtcDateTime).Value;
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        tour.CompleteBooking(booking.Id).IsSuccess.ShouldBeTrue();
        tour.UpdateBookingNotes(booking.Id, notes).IsSuccess.ShouldBeTrue();
        if (notes is null)
        {
            tour.EraseBookingStaffText(booking.Id).IsSuccess.ShouldBeTrue();
        }

        tours.Add(tour);
        return booking;
    }

    /// <summary>Saves a lineage whose only revision is finalized and returns that revision's identifier.</summary>
    public async Task<Guid> AddFinalizedRevision(CancellationToken ct)
    {
        var now = Now.UtcDateTime;
        var auditContext = DocumentAuditTestData.CreateContext();
        var lineage = DocumentLineageTestData.Create(now: now);
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        lineage.BeginReview(revision.Id, now, auditContext).IsSuccess.ShouldBeTrue();
        lineage.Approve(revision.Id, now, auditContext).IsSuccess.ShouldBeTrue();
        lineage.Finalize(revision.Id, "artifact"u8.ToArray(), now, auditContext, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
        var dbContext = scope.DbContext;
        dbContext.DocumentLineages.Add(lineage);
        await dbContext.SaveChangesAsync(ct);
        dbContext.ChangeTracker.Clear();
        return revision.Id;
    }

    /// <summary>Saves a lineage whose only revision is an unfinalized draft of a registered template and returns that revision.</summary>
    public async Task<DocumentDraft> AddDraftRevision(CancellationToken ct)
    {
        var lineage = DocumentLineageTestData.Create(now: Now.UtcDateTime);
        var dbContext = scope.DbContext;
        dbContext.DocumentLineages.Add(lineage);
        await dbContext.SaveChangesAsync(ct);
        dbContext.ChangeTracker.Clear();
        return lineage.Revisions.ShouldHaveSingleItem();
    }

    /// <summary>Saves what the target tracked, then reads the lineage of the revision from the restored database.</summary>
    public async Task<DocumentLineage> SaveAndReadLineage(Guid revisionId, CancellationToken ct)
    {
        var dbContext = scope.DbContext;
        await dbContext.SaveChangesAsync(ct);
        dbContext.ChangeTracker.Clear();
        return await dbContext.DocumentLineages.AsNoTracking()
            .Include(lineage => lineage.Revisions)
            .SingleAsync(lineage => lineage.Revisions.Any(revision => revision.Id == revisionId), ct);
    }

    /// <summary>Saves what the target tracked, then reads the data-subject request case from the restored database.</summary>
    public async Task<SubjectRequestCase?> SaveAndReadCase(Guid caseId, CancellationToken ct)
    {
        var dbContext = scope.DbContext;
        await dbContext.SaveChangesAsync(ct);
        dbContext.ChangeTracker.Clear();
        return await dbContext.SubjectRequestCases.AsNoTracking().SingleOrDefaultAsync(subjectCase => subjectCase.Id == caseId, ct);
    }

    /// <summary>Returns whether the restored database still holds the revision.</summary>
    public async Task<bool> HasRevision(Guid revisionId, CancellationToken ct) =>
        await scope.DbContext.DocumentDrafts.AsNoTracking().AnyAsync(document => document.Id == revisionId, ct);

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await scope.DisposeAsync();
}
