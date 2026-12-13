using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Document store holding one booking document lineage, as a draft or finalized with a sealed artifact.</summary>
internal sealed class LifecycleDocumentStore : IDocumentStore
{
    private static readonly DateTime CreatedAt = new(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc);

    private readonly DocumentLineage lineage;
    private readonly byte[]? artifact;

    private LifecycleDocumentStore(DocumentLineage lineage, byte[]? artifact)
    {
        this.lineage = lineage;
        this.artifact = artifact;
    }

    /// <summary>Gets the only document revision of the lineage.</summary>
    public DocumentDraft Document => lineage.Revisions.ShouldHaveSingleItem();

    /// <summary>Creates a store whose document is still a draft, so it has no artifact.</summary>
    public static LifecycleDocumentStore Draft() => new(CreateLineage(DocumentType.BookingConfirmationContract), null);

    /// <summary>Creates a store whose document is a payment instruction, which only the payment workflow may release.</summary>
    public static LifecycleDocumentStore PaymentInstructions() => new(CreateLineage(DocumentType.PaymentInstructions), null);

    /// <summary>Creates a store whose document was reviewed, approved and finalized with the artifact.</summary>
    public static LifecycleDocumentStore Finalized(byte[] artifact)
    {
        var lineage = CreateLineage(DocumentType.BookingConfirmationContract);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        var audit = Audit();
        lineage.BeginReview(documentId, CreatedAt, audit).IsSuccess.ShouldBeTrue();
        lineage.Approve(documentId, CreatedAt, audit).IsSuccess.ShouldBeTrue();
        lineage.Finalize(documentId, artifact, CreatedAt, audit, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
        return new LifecycleDocumentStore(lineage, artifact);
    }

    /// <inheritdoc />
    public void Add(DocumentLineage document) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task<DocumentLineage?> GetByDocumentId(Guid documentId, CancellationToken ct) =>
        Task.FromResult(documentId == Document.Id ? lineage : null);

    /// <inheritdoc />
    public Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct) =>
        Task.FromResult<ReadOnlyMemory<byte>?>(documentId == Document.Id && artifact is not null ? artifact : null);

    /// <inheritdoc />
    public Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTime now, HeldDocumentLineages heldLineages, CancellationToken ct) =>
        throw new NotSupportedException();

    private static DocumentAuditContext Audit() => DocumentAuditContext.Create("synthetic-staff", Guid.CreateVersion7().ToString("N")).Value;

    private static DocumentLineage CreateLineage(DocumentType type)
    {
        var field = DocumentField.Create("greeting", "Greeting", "Hello", DocumentPrivacyClassification.PersonalData, true).Value;
        var content = new DocumentDraftContent(
            "tour-service-contract",
            "1",
            "test-source",
            [field],
            "test-branding",
            "Test Operator",
            null,
            "#102030",
            "#405060",
            "#ffffff",
            "#111111",
            "serif",
            "sans-serif",
            "Test Operator")
        {
            BrandingSourceRevision = 1,
            TravelerCustomerIds = [Guid.CreateVersion7()]
        };
        var lineage = DocumentLineage.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            type,
            DocumentAudience.Customer,
            content,
            CreatedAt,
            Audit()).Value;
        lineage.ClearDomainEvents();
        return lineage;
    }
}
