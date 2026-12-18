using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Changes a member's role against the active approvers that the directory holds when the change is saved.</summary>
public sealed class ChangeStaffMemberRoleCommandHandler(
    IStaffDirectoryStore store,
    StaffingReader reader,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ChangeStaffMemberRoleCommand, Result>
{
    /// <inheritdoc />
    public async ValueTask<Result> Handle(ChangeStaffMemberRoleCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.Role.CanApprove() && !command.RoleConfirmed)
        {
            return StaffErrors.RoleNotConfirmed();
        }

        var current = await reader.ForDecision(command.ActorId, ct);
        var member = await store.GetById(command.MemberId, ct);
        if (member is null)
        {
            return StaffErrors.MemberNotFound();
        }

        var changed = member.ChangeRole(command.Role, command.ActorId, clock.GetUtcNow(), current);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
