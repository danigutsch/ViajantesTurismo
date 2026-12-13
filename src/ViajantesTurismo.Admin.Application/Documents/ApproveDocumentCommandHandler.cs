using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Approves a document after staff review completes.</summary>
public sealed class ApproveDocumentCommandHandler(
    IDocumentStore documentStore,
    TimeProvider timeProvider,
    IDocumentSourceVersionReader sourceVersionReader)
    : ICommandHandler<ApproveDocumentCommand, Result>
{
    /// <summary>Approves a reviewable document draft.</summary>
    public async ValueTask<Result> Handle(ApproveDocumentCommand command, CancellationToken ct)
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

        var stateResult = document.Lineage.CheckApprovable(revision.Id);
        if (stateResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document, revision);
            return stateResult;
        }

        var sourceVersionRead = await sourceVersionReader.ReadFor(document, ct);
        if (sourceVersionRead.Result.IsFailure)
        {
            command.DeferRejectionAudit(sourceVersionRead.AuditReasonCode, document, revision);
            return sourceVersionRead.Result.ConvertError();
        }

        var currentOrigin = CurrentDocumentOrigin.Of(revision, sourceVersionRead.Result.Value, DocumentTemplates.Registry);
        var result = currentOrigin.IsSuccess
            ? document.Approve(revision.Id, currentOrigin.Value, now, command.AuditContext)
            : currentOrigin.ConvertError();
        if (result.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document, revision);
            return result;
        }

        await documentStore.Save(document, ct);
        return Result.Ok();
    }
}
