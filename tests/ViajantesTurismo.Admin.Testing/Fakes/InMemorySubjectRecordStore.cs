using System.Collections.ObjectModel;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Testing.Fakes;

/// <summary>Serves synthetic subject inventories and records which document revisions an erasure deleted.</summary>
public sealed class InMemorySubjectRecordStore : ISubjectRecordStore
{
    private readonly Dictionary<Guid, List<SubjectDocumentRecord>> _documents = [];

    /// <summary>Gets every document revision an erasure deleted.</summary>
    public Collection<Guid> ErasedDocumentIds { get; } = [];

    /// <summary>Links a document revision to a subject.</summary>
    /// <param name="customerId">The subject.</param>
    /// <param name="document">The revision.</param>
    public void Link(Guid customerId, SubjectDocumentRecord document)
    {
        if (!_documents.TryGetValue(customerId, out var documents))
        {
            documents = [];
            _documents[customerId] = documents;
        }

        documents.Add(document);
    }

    /// <inheritdoc />
    public Task<SubjectRecordInventory> Locate(Guid customerId, CancellationToken ct) =>
        Task.FromResult(new SubjectRecordInventory(customerId, _documents.TryGetValue(customerId, out var documents) ? [.. documents] : []));

    /// <inheritdoc />
    public Task<int> EraseUnfinalizedDocumentRevisions(IReadOnlyCollection<Guid> documentIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(documentIds);
        var erased = 0;
        foreach (var documents in _documents.Values)
        {
            erased += documents.RemoveAll(document => documentIds.Contains(document.DocumentId) && !document.IsFinalized);
        }

        foreach (var id in documentIds)
        {
            ErasedDocumentIds.Add(id);
        }

        return Task.FromResult(erased);
    }
}
