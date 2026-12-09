using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Entity Framework persistence for the append-only document disposition history.</summary>
internal sealed class DocumentDispositionHistoryStore(AdminWriteDbContext dbContext) : IDocumentDispositionHistoryStore
{
    /// <inheritdoc />
    public void Add(DocumentDispositionEntry entry) => dbContext.DocumentDispositionEntries.Add(entry);

    /// <inheritdoc />
    public void Add(DocumentDispositionWatermark watermark) => dbContext.DocumentDispositionWatermarks.Add(watermark);

    /// <inheritdoc />
    public async Task<DocumentDispositionWatermark?> FindLatestWatermark(CancellationToken ct) =>
        await dbContext.DocumentDispositionWatermarks.AsNoTracking()
            .OrderByDescending(watermark => watermark.CompleteThrough)
            .ThenByDescending(watermark => watermark.Id)
            .FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public async Task<int> CountEntries(DateTimeOffset since, DateTimeOffset through, CancellationToken ct) =>
        await dbContext.DocumentDispositionEntries.AsNoTracking().CountAsync(entry => entry.OccurredAt >= since && entry.OccurredAt <= through, ct);

    /// <inheritdoc />
    public async Task<DocumentDispositionHistorySnapshot> ReadSnapshot(DateTimeOffset since, CancellationToken ct)
    {
        var entries = await dbContext.DocumentDispositionEntries.AsNoTracking()
            .Where(entry => entry.OccurredAt >= since)
            .ToArrayAsync(ct);
        return new DocumentDispositionHistorySnapshot(since, [.. entries.Order(DocumentDispositionEntry.ReplayOrder)], await FindLatestWatermark(ct));
    }

    /// <inheritdoc />
    public async Task<DocumentRestoredHistory> ReadRestored(IReadOnlyCollection<Guid> entryIds, DateTimeOffset since, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entryIds);

        var ids = entryIds.ToArray();
        var present = await dbContext.DocumentDispositionEntries.AsNoTracking()
            .Where(entry => ids.Contains(entry.Id))
            .Select(entry => entry.Id)
            .ToArrayAsync(ct);
        var unknown = await dbContext.DocumentDispositionEntries.AsNoTracking()
            .CountAsync(entry => entry.OccurredAt >= since && !ids.Contains(entry.Id), ct);
        var newest = await dbContext.DocumentDispositionEntries.AsNoTracking()
            .MaxAsync(entry => (DateTimeOffset?)entry.OccurredAt, ct);
        return new DocumentRestoredHistory(present.ToHashSet(), newest, unknown, await FindLatestWatermark(ct));
    }
}
