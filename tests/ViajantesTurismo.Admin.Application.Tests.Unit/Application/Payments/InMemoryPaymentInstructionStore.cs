using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>
/// Keeps instruction snapshots and audits in memory and reads revision state from the document store, without protecting anything.
/// </summary>
/// <param name="documents">The document store holding the instruction revisions.</param>
internal sealed class InMemoryPaymentInstructionStore(FakeDocumentStore documents) : IPaymentInstructionStore
{
    private readonly Dictionary<Guid, PaymentInstructionSnapshot> _snapshots = [];
    private readonly List<PaymentInstructionAuditMetadata> _audits = [];

    /// <summary>Gets the staged audits in recorded order.</summary>
    public IReadOnlyList<PaymentInstructionAuditMetadata> Audits => _audits.AsReadOnly();

    /// <summary>Gets or sets a value indicating whether the protected artifact can no longer be read.</summary>
    public bool ArtifactUnreadable
    {
        get; set;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Guid>> GetDocumentIds(Guid bookingId, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>(IdsFor(bookingId));

    /// <inheritdoc />
    public Task<(IReadOnlyList<Guid> Items, PageWindow Window)> GetDocumentIdPage(Guid bookingId, int? page, int pageSize, CancellationToken ct)
    {
        var ids = IdsFor(bookingId);
        var window = PageWindow.Create(page, pageSize, ids.Length);
        return Task.FromResult<(IReadOnlyList<Guid>, PageWindow)>(([.. ids.Skip(window.Skip).Take(window.Take)], window));
    }

    /// <inheritdoc />
    public async Task<(long Version, bool IsRetired)?> GetDocumentState(Guid documentId, CancellationToken ct)
    {
        var lineage = await documents.GetByDocumentId(documentId, ct);
        var revision = lineage?.GetRevision(documentId);
        return lineage is null || revision is null ? null : (lineage.Version, revision.IsRetired);
    }

    /// <summary>Returns the stored snapshot with the revision's current finalization instant.</summary>
    public Task<PaymentInstructionSnapshot?> GetSnapshot(Guid documentId, CancellationToken ct)
    {
        if (!_snapshots.TryGetValue(documentId, out var snapshot))
        {
            return Task.FromResult<PaymentInstructionSnapshot?>(null);
        }

        DateTimeOffset? finalizedAt = documents.Documents.GetValueOrDefault(documentId)?.FinalizedAt is { } finalized ? new DateTimeOffset(finalized, TimeSpan.Zero) : null;
        return Task.FromResult<PaymentInstructionSnapshot?>(snapshot with
        {
            FinalizedAt = finalizedAt
        });
    }

    /// <summary>Stores the snapshot and indexes the revision, as the tracked lineage would be after the command commits.</summary>
    public Task SaveSnapshot(DocumentDraft document, FrozenPaymentInstruction terms, PaymentAccount account, string actorId, DateTimeOffset now, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _snapshots.Add(document.Id, new PaymentInstructionSnapshot(document.Id, document.Revision, terms, account.Current.Recipient, actorId, now));
        documents.Documents[document.Id] = document;
        return Task.CompletedTask;
    }

    /// <summary>Returns a copy, because the workflow zeroes the plaintext it passes in.</summary>
    public byte[] ProtectArtifact(Guid documentId, byte[] artifact) => [.. artifact];

    /// <inheritdoc />
    public void AddAudit(Guid bookingId, PaymentInstructionAuditMetadata metadata) => _audits.Add(metadata);

    /// <inheritdoc />
    public Task<IReadOnlyList<PaymentInstructionAuditMetadata>> GetAudits(Guid documentId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PaymentInstructionAuditMetadata>>([.. _audits.Where(audit => audit.DocumentId == documentId)]);

    /// <inheritdoc />
    public Task<PaymentInstructionAuditMetadata?> GetLatestAudit(Guid documentId, IReadOnlyList<PaymentInstructionAuditOperation> operations, CancellationToken ct) =>
        Task.FromResult(_audits.LastOrDefault(audit => audit.DocumentId == documentId && operations.Contains(audit.Operation)));

    /// <inheritdoc />
    public Task<(IReadOnlyList<PaymentInstructionAuditMetadata> Items, PageWindow Window)?> GetReviewPage(Guid documentId, int? page, int pageSize, CancellationToken ct)
    {
        if (!_snapshots.ContainsKey(documentId))
        {
            return Task.FromResult<(IReadOnlyList<PaymentInstructionAuditMetadata>, PageWindow)?>(null);
        }

        var reviews = _audits.Where(audit => audit.DocumentId == documentId
            && audit.Operation is PaymentInstructionAuditOperation.ReviewAccepted or PaymentInstructionAuditOperation.ReviewChangesRequested).ToArray();
        var window = PageWindow.Create(page, pageSize, reviews.Length);
        return Task.FromResult<(IReadOnlyList<PaymentInstructionAuditMetadata>, PageWindow)?>(([.. reviews.Skip(window.Skip).Take(window.Take)], window));
    }

    /// <summary>Returns the finalized artifact bytes unless the artifact was made unreadable.</summary>
    public Task<byte[]?> GetArtifact(Guid documentId, CancellationToken ct) =>
        Task.FromResult(!ArtifactUnreadable && documents.Documents.GetValueOrDefault(documentId) is { HasAvailableFinalizedArtifact: true } document
            ? document.CopyFinalizedArtifactContent()?.ToArray()
            : null);

    private Guid[] IdsFor(Guid bookingId) =>
        [.. _snapshots.Values.Where(snapshot => snapshot.Terms.BookingId == bookingId).OrderByDescending(snapshot => snapshot.Revision).Select(snapshot => snapshot.DocumentId)];
}
