using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Voids a document revision without changing its finalized artifact, and records the void in the disposition history in the
/// same transaction, so a restore replay voids the revision again.
/// </summary>
public sealed class VoidDocumentCommandHandler(
    IDocumentDispositionHistoryStore history,
    IDocumentStore documentStore,
    TimeProvider timeProvider)
    : ICommandHandler<VoidDocumentCommand, Result>
{
    /// <summary>Records a bounded staff reason, persists the voided status and records the void in the disposition history.</summary>
    public async ValueTask<Result> Handle(VoidDocumentCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.ClearRejectionAudit();
        if (command.AuditContext is null)
        {
            return DocumentAuditErrors.AuditContextRequired();
        }

        var now = timeProvider.GetUtcNow();
        var document = await documentStore.GetByDocumentId(command.DocumentId, ct);
        if (document?.Lineage.GetRevision(command.DocumentId) is not { } revision)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.DocumentNotFound);
            return DocumentErrors.DocumentNotFound();
        }

        if (document.RequiresPaymentInstructionWorkflow)
        {
            return Domain.Payments.FinancialErrors.Invalid("paymentInstructionLifecycle");
        }

        var result = document.Void(revision.Id, command.Reason, now, command.AuditContext);
        if (result.IsFailure)
        {
            command.DeferRejectionAudit(
                result.Status == ResultStatus.Invalid
                    ? DocumentAuditReasonCode.ValidationRejected
                    : DocumentAuditReasonCode.StateConflict,
                document,
                revision);
            return result;
        }

        history.Add(DocumentDispositionHistoryRecords.Voided(document, revision.Id));
        await documentStore.Save(document, ct);
        return Result.Ok();
    }
}
