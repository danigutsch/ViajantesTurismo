using SharedKernel.AuditTrail;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps document lifecycle domain events to audit records.</summary>
internal static class DocumentAuditTrailMappings
{
    /// <summary>Maps a lifecycle event to a succeeded audit record stamped in UTC.</summary>
    [AuditTrailMapping]
    public static DocumentAuditRecord Map(DocumentLifecycleAuditDomainEvent domainEvent, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var recordResult = DocumentAuditRecord.Create(
            domainEvent.ActorId,
            domainEvent.DocumentId,
            domainEvent.BookingId,
            domainEvent.DocumentRevision,
            domainEvent.Operation,
            DocumentAuditOutcome.Succeeded,
            GetSuccessReasonCode(domainEvent.Operation),
            domainEvent.CorrelationId,
            occurredAt.UtcDateTime,
            tourId: domainEvent.TourId);
        if (recordResult.IsFailure)
        {
            throw new InvalidOperationException("A successful document lifecycle event produced invalid audit metadata.");
        }

        return recordResult.Value;
    }

    private static DocumentAuditReasonCode GetSuccessReasonCode(DocumentAuditOperation operation) => operation switch
    {
        DocumentAuditOperation.Finalize => DocumentAuditReasonCode.ManualFinalize,
        DocumentAuditOperation.Regenerate => DocumentAuditReasonCode.ManualRegeneration,
        DocumentAuditOperation.Void => DocumentAuditReasonCode.ManualVoid,
        DocumentAuditOperation.AcknowledgeChanges => DocumentAuditReasonCode.ManualAcknowledgement,
        DocumentAuditOperation.Generate or
            DocumentAuditOperation.BeginReview or
            DocumentAuditOperation.RequestChanges or
            DocumentAuditOperation.UpdateField or
            DocumentAuditOperation.Approve => DocumentAuditReasonCode.ManualOperation,
        _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unsupported lifecycle audit operation."),
    };
}
