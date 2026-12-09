using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Payments;

/// <summary>Holds one retained instruction revision with one recorded review; every write is unexpected at the HTTP boundary.</summary>
/// <param name="snapshot">The retained instruction.</param>
internal sealed class RetainedPaymentInstructionStore(PaymentInstructionSnapshot snapshot) : IPaymentInstructionStore
{
    /// <summary>The version of the retained document.</summary>
    public const long DocumentVersion = 3;

    private readonly PaymentInstructionAuditMetadata _review = new(
        snapshot.DocumentId, snapshot.Revision, "reviewer", snapshot.CreatedAt, PaymentInstructionAuditOperation.ReviewAccepted, FinancialReason.InstructionApproved, false);

    /// <inheritdoc />
    public Task<IReadOnlyList<Guid>> GetDocumentIds(Guid bookingId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(bookingId == snapshot.Terms.BookingId ? [snapshot.DocumentId] : []);

    /// <inheritdoc />
    public Task<(IReadOnlyList<Guid> Items, PageWindow Window)> GetDocumentIdPage(Guid bookingId, int? page, int pageSize, CancellationToken ct) =>
        Task.FromResult<(IReadOnlyList<Guid>, PageWindow)>(([snapshot.DocumentId], PageWindow.Create(page, pageSize, 1)));

    /// <inheritdoc />
    public Task<(long Version, bool IsRetired)?> GetDocumentState(Guid documentId, CancellationToken ct) =>
        Task.FromResult<(long, bool)?>(documentId == snapshot.DocumentId ? (DocumentVersion, false) : null);

    /// <inheritdoc />
    public Task<PaymentInstructionSnapshot?> GetSnapshot(Guid documentId, CancellationToken ct) =>
        Task.FromResult(documentId == snapshot.DocumentId ? snapshot : null);

    /// <inheritdoc />
    public Task SaveSnapshot(DocumentDraft document, FrozenPaymentInstruction terms, PaymentAccount account, string actorId, DateTimeOffset now, CancellationToken ct) =>
        throw new InvalidOperationException("Unexpected write in HTTP boundary test.");

    /// <inheritdoc />
    public byte[] ProtectArtifact(Guid documentId, byte[] artifact) => throw new InvalidOperationException("Unexpected artifact write in HTTP boundary test.");

    /// <inheritdoc />
    public void AddAudit(Guid bookingId, PaymentInstructionAuditMetadata metadata) => throw new InvalidOperationException("Unexpected audit write in HTTP boundary test.");

    /// <inheritdoc />
    public Task<IReadOnlyList<PaymentInstructionAuditMetadata>> GetAudits(Guid documentId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PaymentInstructionAuditMetadata>>(documentId == snapshot.DocumentId ? [_review] : []);

    /// <inheritdoc />
    public Task<PaymentInstructionAuditMetadata?> GetLatestAudit(Guid documentId, IReadOnlyList<PaymentInstructionAuditOperation> operations, CancellationToken ct) =>
        Task.FromResult(documentId == snapshot.DocumentId && operations.Contains(_review.Operation) ? _review : null);

    /// <inheritdoc />
    public Task<(IReadOnlyList<PaymentInstructionAuditMetadata> Items, PageWindow Window)?> GetReviewPage(Guid documentId, int? page, int pageSize, CancellationToken ct) =>
        Task.FromResult<(IReadOnlyList<PaymentInstructionAuditMetadata>, PageWindow)?>(
            documentId == snapshot.DocumentId ? ([_review], PageWindow.Create(page, pageSize, 1)) : null);

    /// <inheritdoc />
    public Task<byte[]?> GetArtifact(Guid documentId, CancellationToken ct) => Task.FromResult<byte[]?>(null);
}
