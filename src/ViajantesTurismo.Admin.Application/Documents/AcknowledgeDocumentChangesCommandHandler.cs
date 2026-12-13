using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Acknowledges the source or template changes of a regenerated document under staff review.</summary>
public sealed class AcknowledgeDocumentChangesCommandHandler(IDocumentStore documentStore)
    : ICommandHandler<AcknowledgeDocumentChangesCommand, Result>
{
    /// <summary>Records the acknowledgement and persists it.</summary>
    public async ValueTask<Result> Handle(AcknowledgeDocumentChangesCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.ClearRejectionAudit();
        if (command.AuditContext is null)
        {
            return DocumentAuditErrors.AuditContextRequired();
        }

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

        var result = document.AcknowledgeChanges(revision.Id, command.AuditContext);
        if (result.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document, revision);
            return result;
        }

        await documentStore.Save(document, ct);
        return Result.Ok();
    }
}
