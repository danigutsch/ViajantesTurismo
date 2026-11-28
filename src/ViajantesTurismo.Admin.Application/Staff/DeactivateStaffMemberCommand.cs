using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Deactivates a staff member.</summary>
/// <param name="MemberId">The member to deactivate.</param>
/// <param name="ActorId">The authenticated Admin who deactivates the member.</param>
public sealed record DeactivateStaffMemberCommand(Guid MemberId, string ActorId) : ICommand<Result>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [StaffDirectoryLock.Key];
}
