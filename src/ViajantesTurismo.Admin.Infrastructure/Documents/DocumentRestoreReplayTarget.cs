using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.DispositionHold;
using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>
/// Applies replayed disposition changes to a restored Admin database inside the replay transaction. Removals, including
/// purged idempotency entries, run immediately in that transaction; hold changes, erasures, finalizations, voids and the
/// changes of data-subject request cases are tracked and saved with the copied history.
/// </summary>
internal sealed class DocumentRestoreReplayTarget(
    AdminWriteDbContext dbContext,
    IDispositionHoldStore holdStore,
    ICustomerStore customers,
    ITourStore tours,
    DocumentStore documents,
    TimeProvider timeProvider,
    [FromKeyedServices(typeof(AdminWriteDbContext))] IIdempotencyRetentionStore idempotency) : IDocumentRestoreReplayTarget
{
    private readonly Dictionary<Guid, TravelDocument> _changedDocuments = [];

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreHold(DocumentHoldPlacement placement, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(placement);

        if (await FindHold(placement.HoldId, ct) is not null)
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        if (!Enum.TryParse<HoldBasis>(placement.Basis, ignoreCase: false, out var basis) || !Enum.IsDefined(basis))
        {
            throw new InvalidOperationException("A replayed hold placement names an unknown hold basis.");
        }

        // WHY: The restored hold keeps its recorded identifier so later release entries and audit records still name it.
        _ = dbContext.Set<Hold>().Add(Hold.Place(
            placement.HoldId,
            DocumentHoldScopes.ForLineage(placement.DocumentLineageId),
            basis,
            placement.PurposeCode,
            placement.AuthorityReference,
            placement.PlacedBy,
            placement.PlacedAt,
            placement.EffectiveFrom,
            placement.ReviewDueAt,
            placement.ExpiresAt));
        return DocumentReplayOutcome.Applied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> ReleaseHold(
        Guid holdId,
        string releasedBy,
        string reasonCode,
        DateTimeOffset releasedAt,
        CancellationToken ct)
    {
        var hold = await FindHold(holdId, ct);
        if (hold is null)
        {
            return DocumentReplayOutcome.Missing;
        }

        if (hold.IsReleased)
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        hold.Release(releasedBy, reasonCode, releasedAt);
        return DocumentReplayOutcome.Applied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreHoldReleaseRequest(DocumentHoldReleaseProposal proposal, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        var requests = dbContext.DocumentHoldReleaseRequests;
        if (await requests.FindAsync([proposal.RequestId], ct) is not null)
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        // WHY: The source had at most one pending request per hold, on a hold that was still in effect.
        if (await FindHold(proposal.HoldId, ct) is not { IsReleased: false }
            || requests.Local.Any(request => request.HoldId == proposal.HoldId && request.IsPending)
            || await requests.AnyAsync(request => request.HoldId == proposal.HoldId && request.ApprovedAt == null, ct))
        {
            return DocumentReplayOutcome.Missing;
        }

        var restored = DocumentHoldReleaseRequest.RestorePending(proposal);
        if (restored.IsFailure)
        {
            throw new InvalidOperationException("A replayed hold release request could not be restored.");
        }

        _ = requests.Add(restored.Value);
        return DocumentReplayOutcome.Applied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> WithdrawHoldReleaseRequest(Guid requestId, CancellationToken ct)
    {
        var requests = dbContext.DocumentHoldReleaseRequests;
        var request = await requests.FindAsync([requestId], ct);
        if (request is null)
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        if (!request.IsPending)
        {
            return DocumentReplayOutcome.Missing;
        }

        // WHY: A stored request is removed at once, like the other removals, so a later request of the same hold in this replay
        // never meets it. A request this replay restored was never stored, so it is only dropped from the pending changes.
        var tracked = dbContext.Entry(request);
        if (tracked.State != EntityState.Added)
        {
            _ = await requests.Where(stored => stored.Id == requestId && stored.ApprovedAt == null).ExecuteDeleteAsync(ct);
        }

        tracked.State = EntityState.Detached;
        return DocumentReplayOutcome.Applied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> ApproveHoldReleaseRequest(
        Guid requestId,
        string approvedBy,
        DateTimeOffset approvedAt,
        int activeStaffCount,
        CancellationToken ct)
    {
        var request = await dbContext.DocumentHoldReleaseRequests.FindAsync([requestId], ct);
        if (request is null || !request.IsPending)
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        if (request.RestoreApproval(approvedBy, approvedAt, activeStaffCount).IsFailure)
        {
            throw new InvalidOperationException("A replayed hold release approval could not be applied.");
        }

        return DocumentReplayOutcome.Applied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RemoveDraftRevision(Guid revisionId, CancellationToken ct)
    {
        var document = _changedDocuments.Values.FirstOrDefault(changed => changed.Lineage.GetRevision(revisionId) is not null);
        if (document is not null)
        {
            // WHY: The removal changes the stored document, so the changes this replay made to it are stored first.
            await documents.Save(document, ct);
            _ = _changedDocuments.Remove(document.Id);
        }

        document ??= await documents.GetByDocumentId(revisionId, ct);
        if (document is null)
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        if (document.Lineage.GetRevision(revisionId) is { FinalizedAt: not null })
        {
            return DocumentReplayOutcome.Missing;
        }

        _ = await documents.DiscardDrafts([revisionId], DraftDiscardReasons.RestoreReplay, timeProvider.GetUtcNow(), ct);
        return DocumentReplayOutcome.Applied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RemoveAuditRecord(Guid recordId, CancellationToken ct)
    {
        var removed = await dbContext.DocumentAuditRecords
            .Where(record => record.Id == recordId)
            .ExecuteDeleteAsync(ct);
        return removed == 0 ? DocumentReplayOutcome.AlreadyApplied : DocumentReplayOutcome.Applied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RemoveIdempotencyEntry(string scope, string key, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var removed = await idempotency.Remove(new IdempotencyOperation(IdempotencyScope.From(scope), IdempotencyKey.From(key)), ct);
        return removed ? DocumentReplayOutcome.Applied : DocumentReplayOutcome.AlreadyApplied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> AnonymizeCustomer(Guid customerId, DateTimeOffset anonymizedAt, CancellationToken ct)
    {
        var customer = await customers.GetById(customerId, ct);
        if (customer is null || customer.IsAnonymized)
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        if (customer.Anonymize(anonymizedAt).IsFailure)
        {
            throw new InvalidOperationException("A replayed customer anonymization could not be applied.");
        }

        return DocumentReplayOutcome.Applied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> EraseBookingStaffText(Guid bookingId, CancellationToken ct)
    {
        var tour = await tours.GetByBookingId(bookingId, ct);
        if (tour is null || !tour.Bookings.Any(booking => booking.Id == bookingId && booking.HasStaffText))
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        if (tour.EraseBookingStaffText(bookingId).IsFailure)
        {
            throw new InvalidOperationException("A replayed booking staff text erasure could not be applied.");
        }

        return DocumentReplayOutcome.Applied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreFinalization(DocumentFinalizationRecord finalization, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(finalization);

        if (await FindDocument(finalization.DocumentLineageId, ct) is not { } document)
        {
            // WHY: The restore holds nothing of this document, so there is no lineage to mark; the replay report counts it.
            return DocumentReplayOutcome.RegenerationRequired;
        }

        var rendered = document.Lineage.GetRevision(finalization.RevisionId) is { FinalizedAt: null }
            ? DocumentFinalizationReproduction.Render(document, finalization.RevisionId, ct)
            : null;
        return Track(document, document.RestoreFinalization(finalization, rendered));
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreVoid(DocumentVoidRecord voided, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(voided);

        // WHY: A restore that holds nothing of this document presents no finalized revision to void.
        return await FindDocument(voided.DocumentLineageId, ct) is { } document
            ? Track(document, document.RestoreVoid(voided))
            : DocumentReplayOutcome.AlreadyApplied;
    }

    /// <inheritdoc />
    public async Task SaveDocuments(CancellationToken ct)
    {
        foreach (var document in _changedDocuments.Values)
        {
            await documents.Save(document, ct);
        }

        _changedDocuments.Clear();
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreSubjectRequestChange(SubjectRequestRecordedChange change, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(change);

        // WHY: A case this replay opened is tracked and not stored yet; the lookup by key finds it before it asks the database.
        var cases = dbContext.SubjectRequestCases;
        var subjectCase = await cases.FindAsync([change.CaseId], ct);
        if (change.Action == SubjectRequestAction.Opened)
        {
            if (subjectCase is not null)
            {
                return DocumentReplayOutcome.AlreadyApplied;
            }

            var opened = SubjectRequestCase.RestoreOpened(change);
            if (opened.IsFailure)
            {
                throw new InvalidOperationException("A replayed data-subject request case could not be opened.");
            }

            _ = cases.Add(opened.Value);
            return DocumentReplayOutcome.Applied;
        }

        if (subjectCase is null)
        {
            return DocumentReplayOutcome.Missing;
        }

        if (subjectCase.Reflects(change))
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        return subjectCase.Restore(change).IsSuccess ? DocumentReplayOutcome.Applied : DocumentReplayOutcome.Missing;
    }

    // A document this replay changed is not stored yet, so a later entry must meet the changed document.
    private async Task<TravelDocument?> FindDocument(Guid lineageId, CancellationToken ct) =>
        _changedDocuments.GetValueOrDefault(lineageId) ?? await documents.GetByLineageId(lineageId, ct);

    private DocumentReplayOutcome Track(TravelDocument document, DocumentReplayOutcome outcome)
    {
        if (outcome is DocumentReplayOutcome.Applied or DocumentReplayOutcome.RegenerationRequired)
        {
            _changedDocuments[document.Id] = document;
        }

        return outcome;
    }

    // A hold this replay restored is tracked and not stored yet, so the store cannot find it; the tracked holds come first.
    private async Task<Hold?> FindHold(Guid holdId, CancellationToken ct) =>
        dbContext.ChangeTracker.Entries<Hold>().Select(entry => entry.Entity).FirstOrDefault(hold => hold.Id == holdId)
        ?? await holdStore.Find(holdId, ct);
}
