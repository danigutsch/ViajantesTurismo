using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>
/// Stages a disposition history entry for each record a store removed, in the unit of work that commits the removal.
/// Only the removing store knows which rows a set-based delete affected, so it records them here.
/// </summary>
internal static class DocumentDispositionHistoryLog
{
    /// <summary>Stages one entry; an entry that cannot be formed is a programming error.</summary>
    /// <param name="dbContext">The write context whose next save commits the removal.</param>
    /// <param name="entry">The entry the domain formed for the removal.</param>
    public static void Record(AdminWriteDbContext dbContext, Result<DocumentDispositionEntry> entry)
    {
        if (entry.IsFailure)
        {
            throw new InvalidOperationException("A removed document record could not form its disposition history entry.");
        }

        _ = dbContext.DocumentDispositionEntries.Add(entry.Value);
    }

    /// <summary>Stages one entry per purged audit record; the no-lineage stamp is recorded as no lineage.</summary>
    /// <param name="dbContext">The write context whose next save commits the removal.</param>
    /// <param name="purged">The purged record identifiers and their lineages.</param>
    /// <param name="purgedAt">When the purge ran, in UTC.</param>
    public static void RecordAuditPurges(
        AdminWriteDbContext dbContext, IEnumerable<(Guid RecordId, Guid? LineageId)> purged, DateTimeOffset purgedAt)
    {
        foreach (var (recordId, lineageId) in purged)
        {
            Record(dbContext, DocumentDispositionEntry.AuditRecordPurged(
                recordId, lineageId == DocumentAuditLineage.NoLineage ? null : lineageId, purgedAt));
        }
    }

    /// <summary>Stages one entry per purged idempotency entry; an entry that cannot be formed is a programming error.</summary>
    /// <param name="dbContext">The write context whose next save commits the entries in the purge transaction.</param>
    /// <param name="purged">The stored scope, key and owning lineage of each purged entry.</param>
    /// <param name="purgedAt">When the purge ran, in UTC.</param>
    public static void RecordIdempotencyPurges(
        AdminWriteDbContext dbContext, IEnumerable<(string Scope, string Key, Guid? LineageId)> purged, DateTimeOffset purgedAt)
    {
        foreach (var (scope, key, lineageId) in purged)
        {
            Record(dbContext, DocumentDispositionEntry.IdempotencyEntryPurged(scope, key, lineageId, purgedAt));
        }
    }
}
