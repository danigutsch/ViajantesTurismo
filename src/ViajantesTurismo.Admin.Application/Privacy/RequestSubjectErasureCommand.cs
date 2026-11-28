using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Requests the erasure of a verified erasure case.</summary>
/// <param name="CaseId">The case.</param>
/// <param name="ActorId">The subject from the authenticated principal.</param>
public sealed record RequestSubjectErasureCommand(Guid CaseId, string ActorId) : ICommand<Result>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [SubjectRequestLock.For(CaseId)];
}
