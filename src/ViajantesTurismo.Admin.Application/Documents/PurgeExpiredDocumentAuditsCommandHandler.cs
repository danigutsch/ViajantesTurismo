using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Purges document audit records once their retention period has elapsed, except those of a held document lineage.</summary>
public sealed class PurgeExpiredDocumentAuditsCommandHandler(
    IDocumentAuditStore auditStore,
    IUnitOfWork unitOfWork,
    DocumentHoldGate holdGate,
    TimeProvider timeProvider) : ICommandHandler<PurgeExpiredDocumentAuditsCommand, Result<DocumentPurgeCounts>>
{
    /// <summary>
    /// Removes expired, unheld document audit records, saves metadata-only evidence of the run with the removal and returns the
    /// purged and held counts. An unknown hold state fails the purge before it removes anything.
    /// </summary>
    public async ValueTask<Result<DocumentPurgeCounts>> Handle(PurgeExpiredDocumentAuditsCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.AuditContext);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var counts = await auditStore.PurgeExpiredRecords(now, holdGate.FindHeldLineages, ct);
        var evidence = DocumentAuditPurgeRecord.Create(
            command.AuditContext.ActorId,
            command.AuditContext.CorrelationId,
            counts.Purged,
            counts.Held,
            now,
            DocumentAuditOutcome.Succeeded,
            now);
        if (evidence.IsFailure)
        {
            return evidence.ConvertError<DocumentAuditPurgeRecord, DocumentPurgeCounts>();
        }

        auditStore.Add(evidence.Value);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok(counts);
    }
}
