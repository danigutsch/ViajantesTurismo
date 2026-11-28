using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Builds and delivers the access export of a verified access case.</summary>
/// <param name="CaseId">The case.</param>
/// <param name="ActorId">The subject from the authenticated principal.</param>
public sealed record DeliverSubjectAccessExportCommand(Guid CaseId, string ActorId)
    : ICommand<Result<GetSubjectAccessExportDto>>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [SubjectRequestLock.For(CaseId)];
}
