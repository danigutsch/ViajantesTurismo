using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Renders and seals an approved document artifact from the registered template version it was generated from, and records
/// the finalization in the disposition history in the same transaction, so a restore replay can reproduce or refuse it.
/// </summary>
public sealed class FinalizeDocumentCommandHandler(
    IDocumentDispositionHistoryStore history,
    IDocumentStore documentStore,
    IUnitOfWork unitOfWork,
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

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var lineage = await documentStore.GetByDocumentId(command.DocumentId, ct);
        var document = lineage?.GetRevision(command.DocumentId);
        if (lineage is null || document is null)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.DocumentNotFound);
            return DocumentErrors.DocumentNotFound();
        }

        if (document.RequiresPaymentInstructionWorkflow)
        {
            return Domain.Payments.FinancialErrors.Invalid("paymentInstructionLifecycle");
        }

        var stateResult = lineage.EnsureCanFinalize(document.Id);
        if (stateResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document);
            return stateResult;
        }

        var sourceVersionRead = await sourceVersionReader.ReadFor(document, ct);
        if (sourceVersionRead.Result.IsFailure)
        {
            command.DeferRejectionAudit(sourceVersionRead.AuditReasonCode, document);
            return sourceVersionRead.Result.ConvertError();
        }

        var freshnessResult = lineage.EnsureSourceIsCurrent(document.Id, sourceVersionRead.Result.Value);
        if (freshnessResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document);
            return freshnessResult;
        }

        var templateResult = lineage.EnsureTemplateIsCurrent(document.Id, _templates);
        if (templateResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document);
            return templateResult;
        }

        var artifactResult = DocumentArtifactRenderer.Render(document, _templates, ct);
        var result = artifactResult.IsSuccess
            ? lineage.Finalize(document.Id, artifactResult.Value, now, auditContext, DocumentArtifactRendererVersion.Current)
            : artifactResult.ConvertError();
        if (result.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document);
            return result;
        }

        history.Add(DocumentDispositionHistoryRecords.Finalized(lineage, document.Id));
        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
