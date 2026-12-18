using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Changes the role of an active staff member.</summary>
/// <param name="MemberId">The member whose role changes.</param>
/// <param name="Role">The new role; only an Admin counts toward two-person controls.</param>
/// <param name="RoleConfirmed">Whether the Admin confirms that the person holds the role at the identity provider; required for an Admin.</param>
/// <param name="ActorId">The authenticated Admin who changes the role.</param>
public sealed record ChangeStaffMemberRoleCommand(Guid MemberId, StaffRole Role, bool RoleConfirmed, string ActorId) : ICommand<Result>;
