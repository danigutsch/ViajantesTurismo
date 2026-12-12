using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>In-memory document store fake.</summary>
internal sealed class FakeDocumentStore(Exception? purgeFailure = null) : IDocumentStore
{
    /// <summary>Document drafts added through lineages.</summary>
    public List<DocumentDraft> AddedDocuments { get; } = [];

    /// <summary>Stored document drafts keyed by document id.</summary>
    public Dictionary<Guid, DocumentDraft> Documents { get; } = [];

    /// <summary>Lineages added to the store.</summary>
    public List<DocumentLineage> AddedLineages { get; } = [];

    /// <summary>Lineage returned by the last successful load, or null when none was loaded.</summary>
    public DocumentLineage? LastLoadedLineage
    {
        get; private set;
    }

    /// <summary>Stores the lineage and indexes each of its revisions.</summary>
    public void Add(DocumentLineage lineage)
    {
        AddedLineages.Add(lineage);
        foreach (var document in lineage.Revisions)
        {
            AddedDocuments.Add(document);
            Documents.Add(document.Id, document);
        }
    }

    /// <summary>Loads the lineage containing the document, restoring it from stored revisions when not added, or null when the document is unknown.</summary>
    public Task<DocumentLineage?> GetByDocumentId(Guid documentId, CancellationToken ct)
    {
        var targetDocument = Documents.GetValueOrDefault(documentId);
        if (targetDocument is null)
        {
            return Task.FromResult<DocumentLineage?>(null);
        }

        var lineage = AddedLineages.FirstOrDefault(candidate => candidate.Id == targetDocument.DocumentLineageId);
        if (lineage is null)
        {
            lineage = DocumentLineage.Restore(Documents.Values
                .Where(revision => revision.DocumentLineageId == targetDocument.DocumentLineageId));
            AddedLineages.Add(lineage);
        }

        LastLoadedLineage = lineage;
        return Task.FromResult<DocumentLineage?>(lineage);
    }

    /// <summary>Returns the stored bytes only for an available finalized revision.</summary>
    public Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct) =>
        Task.FromResult(Documents.GetValueOrDefault(documentId) is { HasAvailableFinalizedArtifact: true } document
            ? document.CopyFinalizedArtifactContent()
            : null);

    /// <summary>Removes expired drafts as of the given time and returns how many were removed.</summary>
    public async Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTime now, HeldDocumentLineages heldLineages, CancellationToken ct)
    {
        if (purgeFailure is not null)
        {
            throw purgeFailure;
        }

        var candidates = Documents.Values.Where(document => document.IsExpiredDraft(now)).ToArray();
        var held = await heldLineages([.. candidates.Select(document => document.DocumentLineageId).Distinct()], ct);
        var expired = candidates.Where(document => !held.Contains(document.DocumentLineageId)).ToArray();
        foreach (var document in expired)
        {
            AddedDocuments.Remove(document);
            Documents.Remove(document.Id);
        }

        return new DocumentPurgeCounts(expired.Length, candidates.Length - expired.Length);
    }
}
