using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>
/// Entity Framework persistence for generated document lineage aggregates.
/// </summary>
internal sealed class DocumentStore(AdminWriteDbContext dbContext) : IDocumentStore
{
    private const int PurgeBatchSize = 500;

    /// <summary>Stages a new lineage for insertion on the next save.</summary>
    public void Add(DocumentLineage lineage) => dbContext.DocumentLineages.Add(lineage);

    /// <summary>Loads the lineage with revision metadata and fields, excluding sealed artifact bodies.</summary>
    public async Task<DocumentLineage?> GetByDocumentId(Guid documentId, CancellationToken ct) =>
        await dbContext.DocumentLineages
            .Include(lineage => lineage.Revisions.OrderBy(revision => revision.Revision))
            .ThenInclude(revision => revision.Fields.OrderBy(field => field.SortOrder))
            .AsSplitQuery()
            .SingleOrDefaultAsync(lineage => lineage.Revisions.Any(revision => revision.Id == documentId), ct);

    /// <inheritdoc />
    public async Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct)
    {
        var content = await ReadVerifiedArtifactContent(
            dbContext, documentId, dbContext.DocumentDrafts.Where(draft => draft.Status == DocumentStatus.Finalized), ct);
        if (content is null)
        {
            return null;
        }

        return new ReadOnlyMemory<byte>(content);
    }

    /// <summary>Reads sealed bytes only when they match the integrity metadata of an eligible revision.</summary>
    internal static async Task<byte[]?> ReadVerifiedArtifactContent(
        AdminWriteDbContext context,
        Guid documentId,
        IQueryable<DocumentDraft> eligibleRevisions,
        CancellationToken ct)
    {
        var artifact = await (
            from body in context.Set<DocumentArtifactBody>()
            join revision in eligibleRevisions on body.DocumentId equals revision.Id
            let content = EF.Property<byte[]>(body, DocumentArtifactBodyConfiguration.ContentField)
            where body.DocumentId == documentId
                && revision.FinalizedArtifactLength > 0
                && revision.FinalizedArtifactLength == content.Length
                && revision.FinalizedArtifactSha256 != null
            select new
            {
                Content = content,
                revision.FinalizedArtifactSha256
            })
            .SingleOrDefaultAsync(ct);

        if (artifact is null)
        {
            return null;
        }

        var digest = DocumentArtifactBody.ComputeSha256(artifact.Content);
        return string.Equals(digest, artifact.FinalizedArtifactSha256, StringComparison.Ordinal) ? artifact.Content : null;
    }

    /// <summary>
    /// Deletes one batch of expired unfinalized drafts, raises the version of the affected lineages or removes them, and returns the counts.
    /// The caller owns the transaction.
    /// </summary>
    public async Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTime now, HeldDocumentLineages heldLineages, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(heldLineages);

        var activeLineages = await ActiveHoldLineages.Find(dbContext, ct);
        var expiredQuery = dbContext.DocumentDrafts
            .Where(document => document.FinalizedAt == null && document.RetentionExpiresAt <= now);
        var preHeldCount = activeLineages.Length == 0
            ? 0
            : await expiredQuery.CountAsync(document => activeLineages.Contains(document.DocumentLineageId), ct);
        var purgeCandidates = await expiredQuery
            .Where(document => !activeLineages.Contains(document.DocumentLineageId))
            .OrderBy(document => document.RetentionExpiresAt)
            .Select(document => new { document.Id, document.DocumentLineageId })
            .Take(PurgeBatchSize)
            .ToArrayAsync(ct);

        if (purgeCandidates.Length == 0)
        {
            return new DocumentPurgeCounts(0, preHeldCount);
        }

        var held = await heldLineages([.. purgeCandidates.Select(candidate => candidate.DocumentLineageId).Distinct()], ct);
        var heldCount = preHeldCount + purgeCandidates.Count(candidate => held.Contains(candidate.DocumentLineageId));
        purgeCandidates = [.. purgeCandidates.Where(candidate => !held.Contains(candidate.DocumentLineageId))];
        if (purgeCandidates.Length == 0)
        {
            return new DocumentPurgeCounts(0, heldCount);
        }

        var removedCount = await DeleteDrafts([.. purgeCandidates.Select(candidate => (candidate.Id, candidate.DocumentLineageId))], now, ct);
        return new DocumentPurgeCounts(removedCount, heldCount);
    }

    private async Task<int> DeleteDrafts((Guid Id, Guid LineageId)[] drafts, DateTime now, CancellationToken ct)
    {
        var draftIds = drafts.Select(draft => draft.Id).ToArray();
        var lineageIds = drafts.Select(draft => draft.LineageId).Distinct().ToArray();

        // The new version comes before the deletion: a command that read the old version then fails, and a revision that another command has
        // just added is committed before the purge looks for lineages without revisions.
        _ = await dbContext.DocumentLineages
            .Where(lineage => lineageIds.Contains(lineage.Id))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(lineage => lineage.Version, lineage => lineage.Version + 1),
                ct);

        var removedCount = await dbContext.DocumentDrafts
            .Where(document => draftIds.Contains(document.Id) && document.FinalizedAt == null && document.RetentionExpiresAt <= now)
            .ExecuteDeleteAsync(ct);
        if (removedCount == 0)
        {
            return 0;
        }

        var remaining = removedCount == draftIds.Length
            ? []
            : await dbContext.DocumentDrafts.Where(document => draftIds.Contains(document.Id)).Select(document => document.Id).ToArrayAsync(ct);
        DocumentDispositionHistoryLog.RecordRemovals(
            dbContext,
            drafts.Where(draft => !remaining.Contains(draft.Id)).Select(draft => (draft.Id, (Guid?)draft.LineageId)),
            DocumentDispositionHistoryLog.DraftPurged,
            now);
        _ = await dbContext.DocumentLineages
            .Where(lineage => lineageIds.Contains(lineage.Id) && !lineage.Revisions.Any())
            .ExecuteDeleteAsync(ct);
        return removedCount;
    }
}
