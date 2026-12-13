using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Loads lineages from another store and never finds sealed artifact content, as when the content row is gone.</summary>
/// <param name="inner">The store that holds the lineages.</param>
internal sealed class ArtifactlessDocumentStore(IDocumentStore inner) : IDocumentStore
{
    /// <summary>Gets the number of artifact content reads.</summary>
    public int ContentReadCount
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public void Add(DocumentLineage lineage) => inner.Add(lineage);

    /// <inheritdoc />
    public async Task<DocumentLineage?> GetByDocumentId(Guid documentId, CancellationToken ct) => await inner.GetByDocumentId(documentId, ct);

    /// <inheritdoc />
    public Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct)
    {
        ContentReadCount++;
        return Task.FromResult<ReadOnlyMemory<byte>?>(null);
    }

    /// <inheritdoc />
    public async Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTime now, HeldDocumentLineages heldLineages, CancellationToken ct) =>
        await inner.PurgeExpiredDrafts(now, heldLineages, ct);
}
