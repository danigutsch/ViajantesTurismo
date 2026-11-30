using SharedKernel.DispositionHold;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>Withdraws the pending release request of a disposition hold on a document lineage; the hold stays in effect.</summary>
/// <param name="DocumentId">Any revision of the lineage the hold belongs to.</param>
/// <param name="HoldId">The hold whose pending release request to withdraw.</param>
/// <param name="AuditContext">The trusted opaque actor and correlation ids; never taken from a request body.</param>
public sealed record WithdrawDocumentHoldReleaseCommand(Guid DocumentId, Guid HoldId, DocumentAuditContext AuditContext)
    : DocumentRejectionAuditedCommand<Result<Hold>>(AuditContext), ITransactionLockDeclaration
{
    /// <inheritdoc />
    public override DocumentAuditOperation AuditOperation => DocumentAuditOperation.WithdrawHoldRelease;

    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [DocumentHoldRelease.LockFor(HoldId)];
}
