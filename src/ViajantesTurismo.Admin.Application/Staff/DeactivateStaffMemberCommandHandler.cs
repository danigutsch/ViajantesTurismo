using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Deactivates a member against the active approvers that the directory holds when the change is saved.</summary>
public sealed class DeactivateStaffMemberCommandHandler(
    IStaffDirectoryStore store,
    StaffingReader reader,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<DeactivateStaffMemberCommand, Result>
{
    /// <inheritdoc />
    public async ValueTask<Result> Handle(DeactivateStaffMemberCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var current = await reader.ForDecision(command.ActorId, ct);
        var member = await store.GetById(command.MemberId, ct);
        if (member is null)
        {
            return StaffErrors.MemberNotFound();
        }

        var deactivated = member.Deactivate(command.Reason, command.ActorId, clock.GetUtcNow(), current);
        if (deactivated.IsFailure)
        {
            return deactivated;
        }

        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
