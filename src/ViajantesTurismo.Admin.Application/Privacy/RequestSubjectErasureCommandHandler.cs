using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>
/// Requests an erasure. With one active staff member the sole Admin's request is approved and carried out at once; with
/// two or more it waits for a different active member to approve it. The request and its decision are recorded in the
/// disposition history.
/// </summary>
public sealed class RequestSubjectErasureCommandHandler(
    ISubjectRequestCaseStore cases,
    StaffingReader staffing,
    SubjectErasureExecutor executor,
    IDocumentDispositionHistoryStore history,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RequestSubjectErasureCommand, Result>
{
    /// <inheritdoc />
    public async ValueTask<Result> Handle(RequestSubjectErasureCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var subjectCase = await cases.GetById(command.CaseId, ct);
        if (subjectCase is null)
        {
            return SubjectRequestErrors.CaseNotFound();
        }

        var now = clock.GetUtcNow();
        var activeStaff = await staffing.ForDecision(command.ActorId, ct);
        var requested = subjectCase.RequestErasure(command.ActorId, now, activeStaff);
        if (requested.IsFailure)
        {
            return requested;
        }

        if (!activeStaff.RequiresSecondPerson)
        {
            var approved = await executor.Approve(subjectCase, command.ActorId, now, activeStaff, ct);
            if (approved.IsFailure)
            {
                return approved;
            }
        }

        SubjectRequestHistoryRecords.Record(history, subjectCase);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
