using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Approves and carries out the pending erasure of a case.</summary>
/// <param name="CaseId">The case.</param>
/// <param name="ActorId">The subject from the authenticated principal.</param>
public sealed record ApproveSubjectErasureCommand(Guid CaseId, string ActorId) : ICommand<Result>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [SubjectRequestLock.For(CaseId)];
}
