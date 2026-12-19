using SharedKernel.Domain;

namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>Records one staff directory change for the metadata-only audit.</summary>
/// <param name="AuditId">The stable identifier of the audit entry.</param>
/// <param name="MemberId">The changed member.</param>
/// <param name="Change">The kind of change.</param>
/// <param name="ActorId">The authenticated opaque subject that made the change.</param>
/// <param name="ActiveStaffCount">The number of active approvers (active Admins) after the change, which is the staffing that two-person controls use.</param>
/// <param name="OccurredAt">The UTC instant of the change.</param>
/// <param name="DeactivationReason">Why the member was deactivated, or <see langword="null"/> for any other change.</param>
public sealed record StaffDirectoryChangedDomainEvent(
    Guid AuditId,
    Guid MemberId,
    StaffDirectoryChange Change,
    string ActorId,
    int ActiveStaffCount,
    DateTimeOffset OccurredAt,
    StaffDeactivationReason? DeactivationReason = null) : IDomainEvent;
