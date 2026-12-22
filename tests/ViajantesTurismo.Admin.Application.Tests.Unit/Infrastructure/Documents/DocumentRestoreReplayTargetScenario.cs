using ViajantesTurismo.Admin.Testing.Builders;
using Microsoft.EntityFrameworkCore;
using SharedKernel.DispositionHold;
using SharedKernel.Testing.Idempotency;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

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
    private readonly DocumentStore documents;

    private DocumentRestoreReplayTargetScenario()
    {
        scope = DocumentAuditTrailSinkTestData.CreateContext();
        documents = DocumentStoreTestData.CreateStore(scope.DbContext);
        Target = new DocumentRestoreReplayTarget(scope.DbContext, holds, customers, tours, documents, new FakeTimeProvider(Now), Idempotency);
    }

    /// <summary>Gets the idempotency store the replay target removes entries from.</summary>
    public InMemoryIdempotencyStore Idempotency { get; } = new();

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

    /// <summary>Restores a pending release request for a new active hold and returns its recorded proposal.</summary>
    public async Task<DocumentHoldReleaseProposal> AddRestoredReleaseRequest(CancellationToken ct)
    {
        var proposal = ProposalFor(AddHold(Guid.CreateVersion7()));
        var outcome = await Target.RestoreHoldReleaseRequest(proposal, ct);
        return outcome == DocumentReplayOutcome.Applied
            ? proposal
            : throw new InvalidOperationException($"The release request was not restored: {outcome}.");
    }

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

    /// <summary>Stores a document whose only revision is finalized and returns that revision's identifier.</summary>
    public async Task<Guid> AddFinalizedRevision(CancellationToken ct)
    {
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var revisionId = document.Latest().Id;
        await documents.Save(document, ct);
        await Store(document.Finalized(revisionId, "artifact"u8.ToArray(), Now), ct);
        return revisionId;
    }

    /// <summary>Stores a document whose only revision is an unfinalized draft of a registered template and returns the document.</summary>
    public async Task<TravelDocument> AddDraftRevision(CancellationToken ct)
    {
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        await Store(document, ct);
        return document;
    }

    /// <summary>Stores a document with an unfinalized draft and the unfinalized revision that replaces it, and returns the document.</summary>
    public async Task<TravelDocument> AddRegeneratedRevision(CancellationToken ct)
    {
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        await documents.Save(document, ct);
        _ = document.Regenerated(document.Latest().Id, Now);
        await Store(document, ct);
        return document;
    }

    /// <summary>Saves what the target tracked, then reads the document of the revision from the restored database.</summary>
    public async Task<TravelDocument> SaveAndReadDocument(Guid revisionId, CancellationToken ct)
    {
        await Target.SaveDocuments(ct);
        await scope.DbContext.SaveChangesAsync(ct);
        scope.DbContext.ChangeTracker.Clear();
        return (await documents.GetByDocumentId(revisionId, ct)).ShouldNotBeNull();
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
        await scope.DbContext.TravelDocumentRevisions.AsNoTracking().AnyAsync(revision => revision.Id == revisionId, ct);

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await scope.DisposeAsync();

    private async Task Store(TravelDocument document, CancellationToken ct)
    {
        await documents.Save(document, ct);
        scope.DbContext.ChangeTracker.Clear();
    }
}
