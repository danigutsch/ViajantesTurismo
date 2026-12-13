using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Moves an eligible draft into staff review.</summary>
public sealed class BeginDocumentReviewCommandHandler(
    IDocumentStore documentStore,
    TimeProvider timeProvider)
    : ICommandHandler<BeginDocumentReviewCommand, Result>
{
    /// <inheritdoc />
    public async ValueTask<Result> Handle(BeginDocumentReviewCommand command, CancellationToken ct)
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

        var result = document.Lineage.BeginReview(revision.Id, command.AuditContext.At(now));
        if (result.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document, revision);
            return result;
        }

        await documentStore.Save(document, ct);
        return Result.Ok();
    }
}
