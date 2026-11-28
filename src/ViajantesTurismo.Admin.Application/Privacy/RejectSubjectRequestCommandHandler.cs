using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Closes an open case without fulfilment and audits the decision.</summary>
public sealed class RejectSubjectRequestCommandHandler(
    ISubjectRequestCaseStore cases,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RejectSubjectRequestCommand, Result>
{
    /// <inheritdoc />
    public async ValueTask<Result> Handle(RejectSubjectRequestCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var subjectCase = await cases.GetById(command.CaseId, ct);
        if (subjectCase is null)
        {
            return SubjectRequestErrors.CaseNotFound();
        }

        var rejected = subjectCase.Reject(command.Input.ReasonCode, command.ActorId, clock.GetUtcNow());
        if (rejected.IsFailure)
        {
            return rejected;
        }

        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
