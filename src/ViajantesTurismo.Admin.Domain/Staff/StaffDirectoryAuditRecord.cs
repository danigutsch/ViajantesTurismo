using SharedKernel.AuditTrail;

namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>
/// Metadata-only evidence of a staff directory change. It names the member by its directory identifier and never holds a
/// display name or the member's subject.
/// </summary>
/// <param name="Id">The audit entry identifier.</param>
/// <param name="MemberId">The changed member.</param>
/// <param name="Change">The kind of change.</param>
/// <param name="ActorId">The authenticated opaque subject that made the change.</param>
/// <param name="ActiveStaffCount">The number of active approvers (active Admins) after the change, which is the staffing that two-person controls use.</param>
/// <param name="OccurredAtUtc">The UTC instant of the change.</param>
/// <param name="DeactivationReason">The code of why the member was deactivated, or <see langword="null"/> for any other change. Never free text.</param>
public sealed record StaffDirectoryAuditRecord(
    Guid Id,
    Guid MemberId,
    StaffDirectoryChange Change,
    string ActorId,
    int ActiveStaffCount,
    DateTime OccurredAtUtc,
    StaffDeactivationReason? DeactivationReason = null) : IAuditTrailEntry;
