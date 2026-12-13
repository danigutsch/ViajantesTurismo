using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Document store holding one booking document, as a draft or finalized with a sealed artifact.</summary>
internal sealed class LifecycleDocumentStore : IDocumentStore
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 18, 0, 0, 0, TimeSpan.Zero);

    private readonly TravelDocument stored;
    private readonly byte[]? artifact;

    private LifecycleDocumentStore(TravelDocument stored, byte[]? artifact)
    {
        this.stored = stored;
        this.artifact = artifact;
    }

    /// <summary>Gets the only revision of the document.</summary>
    public DocumentRevision Revision => stored.Lineage.Revisions.ShouldHaveSingleItem();

    /// <summary>Gets the booking the document was generated for.</summary>
    public Guid? BookingId => stored.BookingId;

    /// <summary>Creates a store whose document is still a draft, so it has no artifact.</summary>
    public static LifecycleDocumentStore Draft() => new(TravelDocumentBuilder.Create(createdAt: CreatedAt), null);

    /// <summary>Creates a store whose document is a payment instruction, which only the payment workflow may release.</summary>
    public static LifecycleDocumentStore PaymentInstructions() =>
        new(TravelDocumentBuilder.Create(createdAt: CreatedAt, type: DocumentType.PaymentInstructions), null);

    /// <summary>Creates a store whose document was reviewed, approved and finalized with the artifact.</summary>
    public static LifecycleDocumentStore Finalized(byte[] artifact)
    {
        var document = TravelDocumentBuilder.Create(createdAt: CreatedAt);
        return new LifecycleDocumentStore(document.Finalized(document.Latest().Id, artifact, CreatedAt), artifact);
    }

    /// <inheritdoc />
    public Task Save(TravelDocument document, CancellationToken ct) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task<TravelDocument?> GetByDocumentId(Guid documentId, CancellationToken ct) =>
        Task.FromResult(documentId == Revision.Id ? stored : null);

    /// <inheritdoc />
    public Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct) =>
        Task.FromResult<ReadOnlyMemory<byte>?>(documentId == Revision.Id && artifact is not null ? artifact : null);

    /// <inheritdoc />
    public Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
}
