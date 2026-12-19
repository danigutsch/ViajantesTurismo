using SharedKernel.AuditTrail;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps a staff directory change to its metadata-only audit entry.</summary>
internal static class StaffDirectoryAuditTrailMappings
{
    /// <summary>Captures the member identifier, change, actor and resulting active count without names or subjects.</summary>
    [AuditTrailMapping]
    public static StaffDirectoryAuditRecord Map(StaffDirectoryChangedDomainEvent domainEvent, DateTimeOffset _)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        return new StaffDirectoryAuditRecord(
            domainEvent.AuditId,
            domainEvent.MemberId,
            domainEvent.Change,
            domainEvent.ActorId,
            domainEvent.ActiveStaffCount,
            domainEvent.OccurredAt.UtcDateTime,
            domainEvent.DeactivationReason);
    }
}
