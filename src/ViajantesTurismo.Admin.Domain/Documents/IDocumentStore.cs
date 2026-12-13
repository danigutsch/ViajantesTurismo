namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Persists travel documents together with their lineage, artifacts and lifecycle audit evidence.</summary>
public interface IDocumentStore
{
    /// <summary>Gets a document by one of its revisions.</summary>
    /// <param name="documentId">The document revision identifier.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>The document with its lineage, or <see langword="null" /> when the revision does not exist.</returns>
    /// <exception cref="OperationCanceledException">The operation was cancelled.</exception>
    Task<TravelDocument?> GetByDocumentId(Guid documentId, CancellationToken ct);

    /// <summary>Stores a new document, or the changes since the observed version, with everything else staged in the unit of work.</summary>
    /// <param name="document">The document.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task that completes when the unit of work is saved. A document that changed since it was read raises a concurrency conflict.</returns>
    /// <exception cref="OperationCanceledException">The operation was cancelled.</exception>
    Task Save(TravelDocument document, CancellationToken ct);

    /// <summary>Reads only the artifact bytes for the specified currently finalized revision.</summary>
    /// <param name="documentId">The document revision identifier.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>The sealed bytes, or <see langword="null" /> if the revision has no available artifact.</returns>
    Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct);

    /// <summary>Removes unfinalized expired document revisions in the transaction of the caller, except those of a held document.</summary>
    /// <param name="now">The expiration cutoff.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>The number of deleted revisions and the number kept because their document is held.</returns>
    /// <exception cref="OperationCanceledException">The operation was cancelled.</exception>
    Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTimeOffset now, CancellationToken ct);
}
