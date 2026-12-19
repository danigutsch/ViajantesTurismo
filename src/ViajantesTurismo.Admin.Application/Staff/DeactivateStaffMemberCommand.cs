using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Deactivates a staff member.</summary>
/// <param name="MemberId">The member to deactivate.</param>
/// <param name="ActorId">The authenticated Admin who deactivates the member.</param>
/// <param name="Reason">Why the member is deactivated; it is audited as a code and never as text.</param>
public sealed record DeactivateStaffMemberCommand(Guid MemberId, string ActorId, StaffDeactivationReason Reason) : ICommand<Result>;
