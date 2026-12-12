using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Registers a new active staff member.</summary>
/// <param name="MemberId">The member identifier chosen by the caller.</param>
/// <param name="SubjectId">The authenticated opaque subject of the new member at the identity provider.</param>
/// <param name="DisplayName">The display name.</param>
/// <param name="ActorId">The authenticated Admin who registers the member.</param>
public sealed record RegisterStaffMemberCommand(Guid MemberId, string SubjectId, string DisplayName, string ActorId)
    : ICommand<Result<Guid>>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [StaffDirectoryLock.Key];
}
