using SharedKernel.DispositionHold;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>Approves the pending release of a disposition hold on a document lineage.</summary>
/// <param name="DocumentId">Any revision of the lineage the hold belongs to.</param>
/// <param name="HoldId">The hold whose pending release to approve.</param>
/// <param name="AuditContext">The trusted opaque actor and correlation ids; never taken from a request body.</param>
public sealed record ApproveDocumentHoldReleaseCommand(Guid DocumentId, Guid HoldId, DocumentAuditContext AuditContext)
    : DocumentRejectionAuditedCommand<Result<Hold>>(AuditContext), ITransactionLockDeclaration
{
    /// <inheritdoc />
    public override DocumentAuditOperation AuditOperation => DocumentAuditOperation.ReleaseHold;

    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [DocumentHoldRelease.LockFor(HoldId)];
}
