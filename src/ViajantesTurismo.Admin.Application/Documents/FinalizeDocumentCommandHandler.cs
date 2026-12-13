using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Renders and seals the approved content of a document while its source and template are unchanged, and records
/// the finalization in the disposition history in the same transaction, so a restore replay can reproduce or refuse it.
/// </summary>
public sealed class FinalizeDocumentCommandHandler(
    IDocumentDispositionHistoryStore history,
    IDocumentStore documentStore,
    TimeProvider timeProvider,
    IDocumentSourceVersionReader sourceVersionReader,
    DocumentTemplateRegistry? templates = null)
    : ICommandHandler<FinalizeDocumentCommand, Result>
{
    private readonly DocumentTemplateRegistry _templates = templates ?? DocumentTemplates.Registry;

    /// <summary>Finalizes the artifact and supersedes older finalized revisions only after success.</summary>
    public async ValueTask<Result> Handle(FinalizeDocumentCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.ClearRejectionAudit();
        var auditContext = command.AuditContext;
        if (auditContext is null)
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

        var stateResult = document.Lineage.CheckSealable(revision.Id);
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

        var currentOrigin = CurrentDocumentOrigin.Of(revision, sourceVersionRead.Result.Value, _templates);
        var freshnessResult = currentOrigin.IsSuccess ? revision.CheckOrigin(currentOrigin.Value) : currentOrigin.ConvertError();
        if (freshnessResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document, revision);
            return freshnessResult;
        }

        var artifactResult = DocumentArtifactRenderer.Render(revision.Content, ct);
        var result = artifactResult.IsSuccess
            ? document.Finalize(revision.Id, artifactResult.Value, currentOrigin.Value, now, auditContext)
            : artifactResult.ConvertError();
        if (result.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document, revision);
            return result;
        }

        history.Add(DocumentDispositionHistoryRecords.Finalized(document, revision.Id));
        await documentStore.Save(document, ct);
        return Result.Ok();
    }
}
