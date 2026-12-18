using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Registers a member against the active staff that the directory holds when the change is saved.</summary>
public sealed class RegisterStaffMemberCommandHandler(
    IStaffDirectoryStore store,
    StaffingReader reader,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RegisterStaffMemberCommand, Result<Guid>>
{
    /// <inheritdoc />
    public async ValueTask<Result<Guid>> Handle(RegisterStaffMemberCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.Role.CanApprove() && !command.RoleConfirmed)
        {
            return StaffErrors.RoleNotConfirmed().ConvertError<Guid>();
        }

        if (await store.GetById(command.MemberId, ct) is not null)
        {
            return CreationResults.AlreadyCreated().ConvertError<Guid>();
        }

        var current = await reader.ForDecision(command.ActorId, ct);
        if (!current.Includes(command.SubjectId) && await store.FindBySubject(command.SubjectId, ct) is not null)
        {
            return StaffErrors.AlreadyRegistered().ConvertError<Guid>();
        }

        var registered = StaffMember.Register(command.MemberId, command.SubjectId, command.DisplayName, command.Role, command.ActorId, clock.GetUtcNow(), current);
        if (registered.IsFailure)
        {
            return registered.ConvertError<StaffMember, Guid>();
        }

        store.Add(registered.Value);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok(registered.Value.Id);
    }
}
