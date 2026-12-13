using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>In-memory document store fake.</summary>
internal sealed class FakeDocumentStore(Exception? purgeFailure = null) : IDocumentStore
{
    private readonly List<TravelDocument> _documents = [];

    /// <summary>Gets the documents that were stored by <see cref="Save"/> for the first time.</summary>
    public List<TravelDocument> AddedDocuments { get; } = [];

    /// <summary>Gets the lifecycle audit entries that were stored with the documents.</summary>
    public List<DocumentLifecycleAuditEntry> AuditEntries { get; } = [];

    /// <summary>Gets the domain events of the stored documents.</summary>
    public List<DocumentChangesAcknowledgedDomainEvent> Acknowledgements { get; } = [];

    /// <summary>Gets how often a document was saved.</summary>
    public int SaveCount
    {
        get; private set;
    }

    /// <summary>Gets the document returned by the last successful load, or null when none was loaded.</summary>
    public TravelDocument? LastLoadedDocument
    {
        get; private set;
    }

    /// <summary>Gets or sets the number of expired revisions that a disposition hold keeps.</summary>
    public int HeldDrafts
    {
        get; set;
    }

    /// <summary>Gets or sets the number of expired revisions that the next purge removes.</summary>
    public int ExpiredDrafts
    {
        get; set;
    }

    /// <summary>Gets the cutoffs of the purges.</summary>
    public List<DateTimeOffset> PurgeCutoffs { get; } = [];

    /// <summary>Holds a document as if it had been stored before.</summary>
    public void Add(TravelDocument document)
    {
        document.Attach(document.Lineage, Math.Max(document.Version, 1));
        document.Lineage.ClearPendingAuditEntries();
        document.ClearDomainEvents();
        _documents.Add(document);
    }

    /// <summary>Returns the document of the revision, or null when the revision is unknown.</summary>
    public Task<TravelDocument?> GetByDocumentId(Guid documentId, CancellationToken ct)
    {
        var document = _documents.Find(candidate => candidate.Lineage.GetRevision(documentId) is not null);
        LastLoadedDocument = document ?? LastLoadedDocument;
        return Task.FromResult(document);
    }

    /// <inheritdoc />
    public Task Save(TravelDocument document, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (document.Version == 0)
        {
            _documents.Add(document);
            AddedDocuments.Add(document);
        }

        SaveCount++;
        AuditEntries.AddRange(document.Lineage.PendingAuditEntries);
        Acknowledgements.AddRange(document.GetDomainEvents().Cast<DocumentChangesAcknowledgedDomainEvent>());
        document.Lineage.ClearPendingAuditEntries();
        document.ClearDomainEvents();
        document.Attach(document.Lineage, document.Version + 1);
        return Task.CompletedTask;
    }

    /// <summary>Returns the stored bytes only for a currently finalized revision.</summary>
    public Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct)
    {
        var document = _documents.Find(candidate => candidate.Lineage.GetRevision(documentId) is { IsFinalized: true });
        return Task.FromResult(document?.GetFacts(documentId)?.CopyArtifactContent());
    }

    /// <summary>Reports the configured counts once, or fails as configured.</summary>
    public Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTimeOffset now, CancellationToken ct)
    {
        if (purgeFailure is not null)
        {
            throw purgeFailure;
        }

        PurgeCutoffs.Add(now);
        var counts = new DocumentPurgeCounts(ExpiredDrafts, HeldDrafts);
        ExpiredDrafts = 0;
        return Task.FromResult(counts);
    }
}
