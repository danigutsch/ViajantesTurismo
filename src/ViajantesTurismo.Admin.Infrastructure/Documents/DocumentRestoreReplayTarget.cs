using Microsoft.EntityFrameworkCore;
using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>
/// Applies replayed disposition changes to a restored Admin database inside the replay transaction. Removals, including
/// purged idempotency entries, run immediately in that transaction; hold changes are tracked and saved with the copied
/// history.
/// </summary>
internal sealed class DocumentRestoreReplayTarget(AdminWriteDbContext dbContext, IDispositionHoldStore holdStore) : IDocumentRestoreReplayTarget
{
    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreHold(DocumentHoldPlacement placement, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(placement);

        if (await holdStore.Find(placement.HoldId, ct) is not null)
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
        var hold = await holdStore.Find(holdId, ct);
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
}
