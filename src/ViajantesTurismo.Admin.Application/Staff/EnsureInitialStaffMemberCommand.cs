using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Registers the signed-in Admin as the initial member when the directory is empty; otherwise does nothing.</summary>
/// <param name="ActorId">The authenticated subject of the signed-in Admin.</param>
/// <param name="DisplayName">The display name from the trusted identity claims.</param>
public sealed record EnsureInitialStaffMemberCommand(string ActorId, string DisplayName) : ICommand<Result>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [StaffDirectoryLock.Key];
}
