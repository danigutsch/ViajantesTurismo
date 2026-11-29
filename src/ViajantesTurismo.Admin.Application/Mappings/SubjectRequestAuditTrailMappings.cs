using SharedKernel.AuditTrail;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps a data-subject request change to its metadata-only audit entry.</summary>
internal static class SubjectRequestAuditTrailMappings
{
    /// <summary>Captures the case identifier, action, status, actor, staffing and counts without references or personal data.</summary>
    [AuditTrailMapping]
    public static SubjectRequestAuditRecord Map(SubjectRequestChangedDomainEvent domainEvent, DateTimeOffset _)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        return new SubjectRequestAuditRecord(
            domainEvent.AuditId,
            domainEvent.CaseId,
            domainEvent.Action,
            domainEvent.Status,
            domainEvent.ActorId,
            domainEvent.ActiveStaffCount,
            domainEvent.VerificationMethod,
            domainEvent.RefusalReason,
            domainEvent.ErasedRecordCount,
            domainEvent.RetainedRecordCount,
            domainEvent.OccurredAt.UtcDateTime);
    }
}
