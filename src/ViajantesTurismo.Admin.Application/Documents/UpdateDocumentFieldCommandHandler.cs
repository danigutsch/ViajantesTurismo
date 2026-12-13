using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Updates an explicitly editable document field.</summary>
public sealed class UpdateDocumentFieldCommandHandler(
    IDocumentStore documentStore,
    TimeProvider timeProvider)
    : ICommandHandler<UpdateDocumentFieldCommand, Result>
{
    /// <summary>Applies and persists the permitted staff override.</summary>
    public async ValueTask<Result> Handle(UpdateDocumentFieldCommand command, CancellationToken ct)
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

        if (command.Value is null)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.ValidationRejected, document, revision);
            return DocumentErrors.ValueRequired("value");
        }

        var result = document.EditField(revision.Id, command.FieldId, command.Value, now, command.AuditContext);
        if (result.IsFailure)
        {
            command.DeferRejectionAudit(
                result.Status == ResultStatus.Conflict
                    ? DocumentAuditReasonCode.StateConflict
                    : DocumentAuditReasonCode.ValidationRejected,
                document,
                revision);
            return result;
        }

        await documentStore.Save(document, ct);
        return Result.Ok();
    }
}
