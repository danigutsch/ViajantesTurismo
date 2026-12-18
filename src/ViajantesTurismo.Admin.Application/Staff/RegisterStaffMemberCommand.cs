using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Registers a new active staff member.</summary>
/// <param name="MemberId">The member identifier chosen by the caller.</param>
/// <param name="SubjectId">The authenticated opaque subject of the new member at the identity provider.</param>
/// <param name="DisplayName">The display name.</param>
/// <param name="Role">The member's role; only an Admin counts toward two-person controls.</param>
/// <param name="RoleConfirmed">Whether the Admin confirms that the person holds the role at the identity provider; required for an Admin.</param>
/// <param name="ActorId">The authenticated Admin who registers the member.</param>
public sealed record RegisterStaffMemberCommand(Guid MemberId, string SubjectId, string DisplayName, StaffRole Role, bool RoleConfirmed, string ActorId)
    : ICommand<Result<Guid>>;
