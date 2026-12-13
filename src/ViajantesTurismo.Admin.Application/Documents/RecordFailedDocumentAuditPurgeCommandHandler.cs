using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Stores metadata-only evidence of a document audit purge that failed.</summary>
public sealed class RecordFailedDocumentAuditPurgeCommandHandler(
    IDocumentAuditStore auditStore,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RecordFailedDocumentAuditPurgeCommand, Result>
{
    /// <summary>Stores evidence of a run that removed nothing.</summary>
    public async ValueTask<Result> Handle(RecordFailedDocumentAuditPurgeCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.AuditContext);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var evidence = DocumentAuditPurgeRecord.Create(
            command.AuditContext.ActorId, command.AuditContext.CorrelationId, 0, 0, now, command.Outcome, now);
        if (evidence.IsFailure)
        {
            return evidence.ConvertError();
        }

        auditStore.Add(evidence.Value);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
