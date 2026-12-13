using Microsoft.EntityFrameworkCore;
using SharedKernel.DispositionHold;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.DispositionHolds;

/// <summary>Reads document lineages and their holds from the Admin write context without tracking.</summary>
internal sealed class DocumentHoldQuery(AdminWriteDbContext dbContext, DocumentWorkflowReader<AdminWriteDbContext> lineages) : IDocumentHoldQuery
{
    /// <inheritdoc />
    public async Task<Guid?> FindLineageId(Guid documentId, CancellationToken ct) =>
        await lineages.Revisions
            .Where(revision => revision.Id == documentId)
            .Select(revision => (Guid?)revision.LineageId)
            .SingleOrDefaultAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> FindLineageIdsOfBooking(Guid bookingId, CancellationToken ct) =>
        await dbContext.TravelDocuments
            .AsNoTracking()
            .Where(document => document.BookingId == bookingId)
            .Select(document => document.Id)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Hold>> ListForLineage(Guid lineageId, CancellationToken ct)
    {
        var scope = DocumentHoldScopes.ForLineage(lineageId);
        var holds = await dbContext.Set<Hold>()
            .AsNoTracking()
            .Where(hold => hold.Scope == scope)
            .ToListAsync(ct);
        return [.. holds.OrderBy(hold => hold.PlacedAt).ThenBy(hold => hold.Id)];
    }

    /// <inheritdoc />
    public async Task<Hold?> FindForLineage(Guid lineageId, Guid holdId, CancellationToken ct)
    {
        var scope = DocumentHoldScopes.ForLineage(lineageId);
        return await dbContext.Set<Hold>()
            .AsNoTracking()
            .Where(hold => hold.Id == holdId && hold.Scope == scope)
            .SingleOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, DocumentHoldReleaseRequest>> FindPendingReleases(IReadOnlyCollection<Guid> holdIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(holdIds);
        if (holdIds.Count == 0)
        {
            return new Dictionary<Guid, DocumentHoldReleaseRequest>();
        }

        return await dbContext.DocumentHoldReleaseRequests
            .AsNoTracking()
            .Where(request => holdIds.Contains(request.HoldId) && request.ApprovedAt == null)
            .ToDictionaryAsync(request => request.HoldId, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, Guid>> FindCurrentDocumentIds(IReadOnlyCollection<Guid> lineageIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(lineageIds);

        if (lineageIds.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        var newest = await lineages.Revisions
            .Where(revision => lineageIds.Contains(revision.LineageId))
            .GroupBy(revision => revision.LineageId)
            .Select(group => group
                .OrderByDescending(revision => revision.Number)
                .Select(revision => new { revision.LineageId, revision.Id })
                .First())
            .ToListAsync(ct);
        return newest.ToDictionary(row => row.LineageId, row => row.Id);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Hold>> Search(DocumentHoldSearch search, int skip, int take, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(search);

        return await search.Apply(dbContext.Set<Hold>().AsNoTracking())
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);
    }
}
