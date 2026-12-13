using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>
/// The lineage an audit record belongs to, stored as a shadow column so the record still resolves to its lineage after
/// the revision it names was purged. Records with no document have none.
/// </summary>
internal static class DocumentAuditLineage
{
    /// <summary>The shadow property and column name.</summary>
    public const string PropertyName = "DocumentLineageId";

    /// <summary>
    /// The stamp for a record whose document did not exist when it was written, so no lineage and therefore no hold can
    /// ever cover it. A record with no document carries a null stamp; the database rejects a null stamp on a record
    /// that names a document.
    /// </summary>
    public static readonly Guid NoLineage = Guid.Empty;

    /// <summary>Stamps every newly added audit record that names a document with the lineage of that document.</summary>
    public static async Task StampAddedRecords(AdminWriteDbContext dbContext, CancellationToken ct)
    {
        var added = dbContext.ChangeTracker.Entries<DocumentAuditRecord>()
            .Where(entry => entry.State == EntityState.Added
                && entry.Entity.DocumentId is not null
                && entry.Property<Guid?>(PropertyName).CurrentValue is null)
            .ToArray();
        if (added.Length == 0)
        {
            return;
        }

        var documentIds = added.Select(entry => entry.Entity.DocumentId!.Value).Distinct().ToArray();
        var lineageByDocument = dbContext.TravelDocumentRevisions.Local
            .Where(revision => documentIds.Contains(revision.Id))
            .ToDictionary(revision => revision.Id, revision => revision.DocumentId);
        var missing = documentIds.Where(id => !lineageByDocument.ContainsKey(id)).ToArray();
        if (missing.Length > 0)
        {
            var stored = await dbContext.TravelDocumentRevisions
                .AsNoTracking()
                .Where(revision => missing.Contains(revision.Id))
                .Select(revision => new { revision.Id, revision.DocumentId })
                .ToListAsync(ct);
            foreach (var revision in stored)
            {
                lineageByDocument[revision.Id] = revision.DocumentId;
            }
        }

        foreach (var entry in added)
        {
            entry.Property(PropertyName).CurrentValue = lineageByDocument.GetValueOrDefault(entry.Entity.DocumentId!.Value, NoLineage);
        }
    }
}
