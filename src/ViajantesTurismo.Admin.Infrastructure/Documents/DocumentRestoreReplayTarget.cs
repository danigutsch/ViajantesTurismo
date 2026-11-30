using Microsoft.EntityFrameworkCore;
using SharedKernel.DispositionHold;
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
    DocumentTemplateRegistry? templates = null) : IDocumentRestoreReplayTarget
{
    private readonly DocumentTemplateRegistry _templates = templates ?? DocumentTemplates.Registry;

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

        var hold = Hold.Place(
            DocumentHoldScopes.ForLineage(placement.DocumentLineageId),
            basis,
            placement.PurposeCode,
            placement.AuthorityReference,
            placement.PlacedBy,
            placement.PlacedAt,
            placement.EffectiveFrom,
            placement.ReviewDueAt,
            placement.ExpiresAt);

        // The restored hold keeps its recorded identifier so later release entries and audit records still name it.
        var entry = dbContext.Entry(hold);
        entry.Property(restored => restored.Id).CurrentValue = placement.HoldId;
        entry.State = EntityState.Added;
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

        // The source had at most one pending request per hold, on a hold that was still in effect.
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

        // A stored request is removed at once, like the other removals, so a later request of the same hold in this replay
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
        var revision = await dbContext.DocumentDrafts.AsNoTracking()
            .Where(document => document.Id == revisionId)
            .Select(document => new { document.DocumentLineageId, Finalized = document.FinalizedAt != null })
            .SingleOrDefaultAsync(ct);
        if (revision is null)
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        if (revision.Finalized)
        {
            return DocumentReplayOutcome.Missing;
        }

        _ = await dbContext.DocumentDrafts
            .Where(document => document.Id == revisionId && document.FinalizedAt == null)
            .ExecuteDeleteAsync(ct);
        _ = await dbContext.DocumentLineages
            .Where(lineage => lineage.Id == revision.DocumentLineageId && lineage.Revisions.Any())
            .ExecuteUpdateAsync(setters => setters.SetProperty(lineage => lineage.Version, lineage => lineage.Version + 1), ct);
        _ = await dbContext.DocumentLineages
            .Where(lineage => lineage.Id == revision.DocumentLineageId && !lineage.Revisions.Any())
            .ExecuteDeleteAsync(ct);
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

        var removed = await dbContext.Database.ExecuteSqlRawAsync(IdempotencyEntryTable.DeleteByScopeAndKey(dbContext), [scope, key], ct);
        return removed == 0 ? DocumentReplayOutcome.AlreadyApplied : DocumentReplayOutcome.Applied;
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

        var lineage = await dbContext.DocumentLineages
            .Include(candidate => candidate.Revisions.OrderBy(revision => revision.Revision))
            .ThenInclude(revision => revision.Fields.OrderBy(field => field.SortOrder))
            .AsSplitQuery()
            .SingleOrDefaultAsync(candidate => candidate.Id == finalization.DocumentLineageId, ct);
        if (lineage is null)
        {
            // The restore holds nothing of this document, so there is no lineage to mark; the replay report counts it.
            return DocumentReplayOutcome.RegenerationRequired;
        }

        var revision = lineage.GetRevision(finalization.RevisionId);
        var rendered = revision is { FinalizedAt: null } ? DocumentFinalizationReproduction.Render(revision, _templates, ct) : null;
        return lineage.RestoreFinalization(finalization, rendered, DocumentFinalizationReproduction.RendererVersion);
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreVoid(DocumentVoidRecord voided, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(voided);

        // A lineage this replay changed earlier is tracked, so the void meets the finalization the replay just restored.
        var lineage = await dbContext.DocumentLineages
            .Include(candidate => candidate.Revisions)
            .SingleOrDefaultAsync(candidate => candidate.Id == voided.DocumentLineageId, ct);

        // A restore that holds nothing of this document presents no finalized revision to void.
        return lineage?.RestoreVoid(voided) ?? DocumentReplayOutcome.AlreadyApplied;
    }

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreSubjectRequestChange(SubjectRequestRecordedChange change, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(change);

        // A case this replay opened is tracked and not stored yet; the lookup by key finds it before it asks the database.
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

    // A hold this replay restored is tracked and not stored yet, so the store cannot find it; the tracked holds come first.
    private async Task<Hold?> FindHold(Guid holdId, CancellationToken ct) =>
        dbContext.ChangeTracker.Entries<Hold>().Select(entry => entry.Entity).FirstOrDefault(hold => hold.Id == holdId)
        ?? await holdStore.Find(holdId, ct);
}
