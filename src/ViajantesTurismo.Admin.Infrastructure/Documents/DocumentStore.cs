using Microsoft.EntityFrameworkCore;
using SharedKernel.DispositionHold;
using SharedKernel.DocumentWorkflow;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Entity Framework persistence for travel documents and the lineages they belong to.</summary>
/// <param name="dbContext">The write context.</param>
/// <param name="lineages">Reads the stored lineages.</param>
/// <param name="workflow">Writes the lineages with their lifecycle audit entries.</param>
/// <param name="holds">Decides which documents a disposition hold restrains.</param>
internal sealed class DocumentStore(
    AdminWriteDbContext dbContext,
    DocumentWorkflowReader<AdminWriteDbContext> lineages,
    DocumentWorkflowStore<AdminWriteDbContext> workflow,
    IDispositionHoldGuard holds) : IDocumentStore
{
    // A batch loads its documents with all their content; the maintenance job repeats it until nothing is due.
    private const int PurgeBatchSize = 50;
    private const string PurgeActor = "document-retention";

    /// <summary>Loads the document of a revision with every revision of its lineage, excluding sealed artifact bodies.</summary>
    public async Task<TravelDocument?> GetByDocumentId(Guid documentId, CancellationToken ct) =>
        await dbContext.TravelDocuments.Attach(await lineages.LoadByRevision(documentId, ct), ct);

    /// <summary>Loads a document by the identity it shares with its lineage, excluding sealed artifact bodies.</summary>
    public async Task<TravelDocument?> GetByLineageId(Guid lineageId, CancellationToken ct) =>
        await dbContext.TravelDocuments.Attach(await lineages.Load(lineageId, ct), ct);

    /// <inheritdoc />
    public async Task Save(TravelDocument document, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (document.Version == 0)
        {
            _ = dbContext.TravelDocuments.Add(document);
        }

        var saved = await dbContext.TranslateConflicts(
            async ct => document.Version == 0
                ? await workflow.Create(document.Lineage, ct)
                : await workflow.Save(document.Lineage, document.Version, ct),
            ct);
        document.Attach(document.Lineage, saved.Required().Version);
    }

    /// <summary>Discards the unfinalized revisions among the given ones and returns how many were removed.</summary>
    /// <param name="revisionIds">The revisions to discard.</param>
    /// <param name="reason">One of <see cref="DraftDiscardReasons"/>.</param>
    /// <param name="discardedAt">When the revisions are discarded.</param>
    /// <param name="ct">The cancellation token.</param>
    public async Task<int> DiscardDrafts(IReadOnlyCollection<Guid> revisionIds, string reason, DateTimeOffset discardedAt, CancellationToken ct)
    {
        var removed = await dbContext.TranslateConflicts(
            async ct => await workflow.DiscardDrafts(revisionIds, reason, OperationOf(reason, discardedAt), ct), ct);
        return removed.Required();
    }

    /// <inheritdoc />
    public async Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct)
    {
        var content = await ReadVerifiedArtifactContent(
            dbContext, documentId, lineages.Revisions.Where(revision => revision.Status == DocumentLifecycleStatus.Finalized), ct);
        if (content is null)
        {
            return null;
        }

        return new ReadOnlyMemory<byte>(content);
    }

    /// <summary>Reads sealed bytes only when they match the integrity metadata of an eligible revision.</summary>
    internal static async Task<byte[]?> ReadVerifiedArtifactContent(
        AdminWriteDbContext context,
        Guid documentId,
        IQueryable<DocumentRevisionRecord> eligibleRevisions,
        CancellationToken ct)
    {
        var artifact = await (
            from body in context.Set<DocumentArtifactBody>()
            join revision in eligibleRevisions on body.DocumentId equals revision.Id
            let content = EF.Property<byte[]>(body, DocumentArtifactBodyConfiguration.ContentField)
            where body.DocumentId == documentId
                && revision.ArtifactLength > 0
                && revision.ArtifactLength == content.Length
                && revision.ArtifactSha256 != null
            select new
            {
                Content = content,
                revision.ArtifactSha256
            })
            .SingleOrDefaultAsync(ct);

        if (artifact is null)
        {
            return null;
        }

        var digest = DocumentArtifactBody.ComputeSha256(artifact.Content);
        return string.Equals(digest, artifact.ArtifactSha256, StringComparison.Ordinal) ? artifact.Content : null;
    }

    /// <inheritdoc />
    public async Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTimeOffset now, CancellationToken ct)
    {
        var purged = await dbContext.TranslateConflicts(
            async ct => await workflow.PurgeExpiredDrafts(
                now, PurgeBatchSize, holds, DocumentHoldScopes.LineageKind, OperationOf(PurgeActor, now), ct),
            ct);
        var counts = purged.Required();
        return new DocumentPurgeCounts(counts.Purged, counts.Held);
    }

    private static DocumentOperationContext OperationOf(string actor, DateTimeOffset at) =>
        new(actor, Guid.CreateVersion7(at).ToString("N"), at);
}
