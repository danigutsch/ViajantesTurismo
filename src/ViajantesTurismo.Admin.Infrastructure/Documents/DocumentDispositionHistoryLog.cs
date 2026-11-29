using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>
/// Stages a disposition history entry for each record a store removed, in the unit of work that commits the removal.
/// Only the removing store knows which rows a set-based delete affected, so it records them here.
/// </summary>
internal static class DocumentDispositionHistoryLog
{
    /// <summary>Stages one entry per removed record; an entry that cannot be formed is a programming error.</summary>
    /// <param name="dbContext">The write context whose next save commits the removal.</param>
    /// <param name="removed">The removed record identifiers and their lineages.</param>
    /// <param name="create">The domain factory for the removal kind.</param>
    /// <param name="removedAtUtc">When the removal ran, in UTC.</param>
    public static void RecordRemovals(
        AdminWriteDbContext dbContext,
        IEnumerable<(Guid RecordId, Guid? LineageId)> removed,
        Func<Guid, Guid?, DateTimeOffset, Result<DocumentDispositionEntry>> create,
        DateTime removedAtUtc)
    {
        var at = new DateTimeOffset(DateTime.SpecifyKind(removedAtUtc, DateTimeKind.Utc));
        foreach (var (recordId, lineageId) in removed)
        {
            var entry = create(recordId, lineageId, at);
            if (entry.IsFailure)
            {
                throw new InvalidOperationException("A removed document record could not form its disposition history entry.");
            }

            _ = dbContext.DocumentDispositionEntries.Add(entry.Value);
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
            var entry = DocumentDispositionEntry.IdempotencyEntryPurged(scope, key, lineageId, purgedAt);
            if (entry.IsFailure)
            {
                throw new InvalidOperationException("A purged document idempotency entry could not form its disposition history entry.");
            }

            _ = dbContext.DocumentDispositionEntries.Add(entry.Value);
        }
    }

    /// <summary>Creates a draft purge entry for a removed revision of a lineage.</summary>
    public static Result<DocumentDispositionEntry> DraftPurged(Guid revisionId, Guid? lineageId, DateTimeOffset at) =>
        DocumentDispositionEntry.DraftRevisionPurged(revisionId, lineageId ?? Guid.Empty, at);

    /// <summary>Creates a data-subject erasure entry for a removed revision of a lineage.</summary>
    public static Result<DocumentDispositionEntry> DraftErased(Guid revisionId, Guid? lineageId, DateTimeOffset at) =>
        DocumentDispositionEntry.DraftRevisionErased(revisionId, lineageId ?? Guid.Empty, at);

    /// <summary>Creates an audit purge entry; the no-lineage stamp is recorded as no lineage.</summary>
    public static Result<DocumentDispositionEntry> AuditPurged(Guid recordId, Guid? lineageId, DateTimeOffset at) =>
        DocumentDispositionEntry.AuditRecordPurged(recordId, lineageId == DocumentAuditLineage.NoLineage ? null : lineageId, at);
}
