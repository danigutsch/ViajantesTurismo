using SharedKernel.AuditTrail;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps document domain events to audit records.</summary>
internal static class DocumentAuditTrailMappings
{
    /// <summary>Maps an acknowledgement to a succeeded audit record stamped in UTC.</summary>
    [AuditTrailMapping]
    public static DocumentAuditRecord Map(DocumentChangesAcknowledgedDomainEvent domainEvent, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var record = DocumentAuditRecord.Create(
            domainEvent.ActorId,
            domainEvent.DocumentId,
            domainEvent.BookingId,
            domainEvent.DocumentRevision,
            DocumentAuditOperation.AcknowledgeChanges,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.ManualAcknowledgement,
            domainEvent.CorrelationId,
            occurredAt.UtcDateTime,
            tourId: domainEvent.TourId);
        if (record.IsFailure)
        {
            throw new InvalidOperationException("An acknowledgement of document changes produced invalid audit metadata.");
        }

        return record.Value;
    }
}
