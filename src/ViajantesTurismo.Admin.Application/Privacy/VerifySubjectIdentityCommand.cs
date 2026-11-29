using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Records how the requester's identity was verified.</summary>
/// <param name="CaseId">The case.</param>
/// <param name="Input">The verification method and opaque evidence reference.</param>
/// <param name="ActorId">The subject from the authenticated principal.</param>
public sealed record VerifySubjectIdentityCommand(Guid CaseId, VerifySubjectIdentityDto Input, string ActorId)
    : ICommand<Result>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [SubjectRequestLock.For(CaseId)];

    /// <inheritdoc />
    public override string ToString() => "VerifySubjectIdentityCommand [redacted]";
}
