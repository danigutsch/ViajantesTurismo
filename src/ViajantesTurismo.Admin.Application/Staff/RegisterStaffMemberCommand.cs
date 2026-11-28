using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Registers a new active staff member.</summary>
/// <param name="SubjectId">The authenticated opaque subject of the new member at the identity provider.</param>
/// <param name="DisplayName">The display name.</param>
/// <param name="ActorId">The authenticated Admin who registers the member.</param>
public sealed record RegisterStaffMemberCommand(string SubjectId, string DisplayName, string ActorId)
    : ICommand<Result<Guid>>, ITransactionLockDeclaration
{
    /// <summary>The member identifier reused across transaction attempts.</summary>
    internal Guid MemberId { get; } = Guid.CreateVersion7();

    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [StaffDirectoryLock.Key];
}
