using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Opens a data-subject request case.</summary>
/// <param name="Input">The case identifier, kind, subject, opaque case reference and receipt date.</param>
/// <param name="ActorId">The subject from the authenticated principal.</param>
public sealed record OpenSubjectRequestCommand(CreateSubjectRequestDto Input, string ActorId) : ICommand<Result>, ITransactionLockDeclaration
{
    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [SubjectRequestLock.For(Input.Id)];

    /// <inheritdoc />
    public override string ToString() => "OpenSubjectRequestCommand [redacted]";
}
