using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;

/// <summary>Supplies one document with a known editable field for API tests.</summary>
internal sealed class DocumentFieldTestStore(TravelDocument document) : IDocumentStore
{
    /// <summary>Gets the seeded document revision ID.</summary>
    internal Guid DocumentId => document.Latest().Id;

    /// <summary>Creates a single draft with an editable greeting.</summary>
    internal static DocumentFieldTestStore Create() =>
        new(TravelDocumentBuilder.Create(createdAt: new DateTimeOffset(2026, 11, 18, 0, 0, 0, TimeSpan.Zero)));

    /// <inheritdoc />
    public Task Save(TravelDocument document, CancellationToken ct) => Task.CompletedTask;

    /// <inheritdoc />
    public Task<TravelDocument?> GetByDocumentId(Guid documentId, CancellationToken ct) =>
        Task.FromResult(documentId == DocumentId ? document : null);

    /// <inheritdoc />
    public Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTimeOffset now, CancellationToken ct) =>
        throw new NotSupportedException();
}
