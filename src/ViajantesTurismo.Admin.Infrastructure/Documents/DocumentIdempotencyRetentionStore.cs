using Microsoft.Extensions.DependencyInjection;
using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>
/// Purges document idempotency entries at or before the cutoff through the Admin write context's retention provider and
/// records each removed entry in the disposition history inside the purge transaction, so a restore can replay the purge.
/// The recorded lineage owner governs holds after revisions are gone, and unattributed document entries are retained.
/// </summary>
internal sealed class DocumentIdempotencyRetentionStore(
    AdminWriteDbContext dbContext,
    [FromKeyedServices(typeof(AdminWriteDbContext))] IIdempotencyRetentionStore retentionStore,
    TimeProvider timeProvider) : IDocumentIdempotencyRetentionStore
{
    private const int PurgeBatchSize = 500;

    /// <summary>
    /// Purges a bounded batch while checking the selected owners in the existing transaction, and saves one disposition
    /// history entry per removed entry in that transaction, so a rollback discards the delete and its history together.
    /// </summary>
    public async Task<DocumentPurgeCounts> PurgeExpiredEntries(DateTimeOffset cutoff, HeldDocumentLineages heldLineages, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(heldLineages);

        var activeOwners = (await ActiveHoldLineages.Find(dbContext, ct))
            .OfType<Guid>()
            .Select(static id => id.ToString("N"))
            .ToArray();
        var result = await retentionStore.PurgeExpiredThroughReporting(
            cutoff,
            DocumentCommandIdempotency.ScopePrefix,
            activeOwners,
            PurgeBatchSize,
            RecordPurgedEntries,
            ct,
            scopePrefix: DocumentCommandIdempotency.ScopePrefix,
            guard: CreateHoldGuard(heldLineages));

        return new DocumentPurgeCounts(checked((int)result.Purged), checked((int)result.Held), checked((int)result.Unattributed));
    }

    // The store calls this after its delete and before the purge transaction ends.
    private async ValueTask RecordPurgedEntries(IReadOnlyList<IdempotencyPurgedEntry> purged, CancellationToken ct)
    {
        DocumentDispositionHistoryLog.RecordIdempotencyPurges(
            dbContext, purged.Select(entry => (entry.Scope, entry.Key, ParseOwner(entry.RetentionOwner))), timeProvider.GetUtcNow());
        _ = await dbContext.SaveChangesAsync(ct);
    }

    private static Func<IReadOnlyCollection<string>, CancellationToken, ValueTask<IReadOnlySet<string>>> CreateHoldGuard(
        HeldDocumentLineages heldLineages) =>
        async (owners, ct) =>
        {
            var lineages = owners.Select(ParseLineage).Distinct().ToArray();
            var held = await heldLineages(lineages, ct);
            return owners.Where(owner => held.Contains(ParseLineage(owner))).ToHashSet(StringComparer.Ordinal);
        };

    private static Guid ParseLineage(string retentionOwner) =>
        Guid.TryParseExact(retentionOwner, "N", out var lineageId) ? lineageId : Guid.Empty;

    private static Guid? ParseOwner(string? retentionOwner) =>
        Guid.TryParseExact(retentionOwner, "N", out var lineageId) && lineageId != Guid.Empty ? lineageId : null;
}
