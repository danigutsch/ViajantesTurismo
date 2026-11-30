using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>
/// Approves a pending erasure. While two or more staff members are active the approver must be a different active member
/// than the requester; a refused approval changes nothing. The decision is recorded in the disposition history.
/// </summary>
public sealed class ApproveSubjectErasureCommandHandler(
    ISubjectRequestCaseStore cases,
    StaffingReader staffing,
    SubjectErasureExecutor executor,
    IDocumentDispositionHistoryStore history,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ApproveSubjectErasureCommand, Result>
{
    /// <inheritdoc />
    public async ValueTask<Result> Handle(ApproveSubjectErasureCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var subjectCase = await cases.GetById(command.CaseId, ct);
        if (subjectCase is null)
        {
            return SubjectRequestErrors.CaseNotFound();
        }

        var activeStaff = await staffing.ForDecision(command.ActorId, ct);
        var approved = await executor.Approve(subjectCase, command.ActorId, clock.GetUtcNow(), activeStaff, ct);
        if (approved.IsFailure)
        {
            return approved;
        }

        SubjectRequestHistoryRecords.Record(history, subjectCase);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
