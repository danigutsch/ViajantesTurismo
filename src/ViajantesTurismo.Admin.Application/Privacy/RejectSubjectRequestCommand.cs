using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Closes a case without fulfilment.</summary>
/// <param name="CaseId">The case.</param>
/// <param name="Input">The opaque reason code.</param>
/// <param name="ActorId">The subject from the authenticated principal.</param>
public sealed record RejectSubjectRequestCommand(Guid CaseId, RejectSubjectRequestDto Input, string ActorId)
    : ICommand<Result>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [SubjectRequestLock.For(CaseId)];

    /// <inheritdoc />
    public override string ToString() => "RejectSubjectRequestCommand [redacted]";
}
