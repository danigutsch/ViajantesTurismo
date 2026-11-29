using SharedKernel.DispositionHold;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>
/// Approves a pending hold release and releases the hold. While two or more staff members are active, the approver must be
/// a different active member than the requester; a self-approval is rejected, audited, and leaves the hold in effect.
/// </summary>
public sealed class ApproveDocumentHoldReleaseCommandHandler(
    IDocumentHoldQuery holdQuery,
    IDispositionHoldStore holdStore,
    IDocumentHoldReleaseStore releaseStore,
    StaffingReader staffing,
    TimeProvider timeProvider,
    DocumentAuditWriter auditWriter,
    IDocumentDispositionHistoryStore history) : ICommandHandler<ApproveDocumentHoldReleaseCommand, Result<Hold>>
{
    /// <summary>Approves the pending release and returns the released hold, or a typed rejection that keeps the hold.</summary>
    public async ValueTask<Result<Hold>> Handle(ApproveDocumentHoldReleaseCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.ClearRejectionAudit();
        if (command.AuditContext is null)
        {
            return DocumentAuditErrors.AuditContextRequired().ConvertError<Hold>();
        }

        if (command.HoldId == Guid.Empty)
        {
            return DocumentAuditErrors.InvalidResourceId().ConvertError<Hold>();
        }

        var lineageId = await holdQuery.FindLineageId(command.DocumentId, ct);
        if (lineageId is null)
        {
            return Reject(DocumentErrors.DocumentNotFound(), command, null, DocumentAuditReasonCode.DocumentNotFound);
        }

        var hold = await holdStore.Find(command.HoldId, ct);
        if (hold is null || hold.Scope != DocumentHoldScopes.ForLineage(lineageId.Value))
        {
            return Reject(DocumentHoldErrors.HoldNotFound(), command, lineageId, DocumentAuditReasonCode.HoldNotFound);
        }

        if (hold.IsReleased)
        {
            return Reject(DocumentHoldErrors.HoldAlreadyReleased(), command, lineageId, DocumentAuditReasonCode.StateConflict, hold);
        }

        var request = await releaseStore.FindPending(hold.Id, ct);
        if (request is null)
        {
            return Reject(DocumentHoldErrors.NoPendingRelease(), command, lineageId, DocumentAuditReasonCode.StateConflict, hold);
        }

        var activeStaff = await staffing.ForDecision(command.AuditContext.ActorId, ct);
        var approved = request.Approve(command.AuditContext.ActorId, timeProvider.GetUtcNow(), activeStaff);
        if (approved.IsFailure)
        {
            var reason = approved.Status == ResultStatus.Invalid ? DocumentAuditReasonCode.ValidationRejected : DocumentAuditReasonCode.IndependentApprovalRequired;
            return Reject(approved, command, lineageId, reason, hold);
        }

        return await DocumentHoldRelease.Complete(hold, request, command.DocumentId, command.AuditContext, auditWriter, history, ct);
    }

    private static Result<Hold> Reject(
        Result rejection,
        ApproveDocumentHoldReleaseCommand command,
        Guid? lineageId,
        DocumentAuditReasonCode reasonCode,
        Hold? hold = null) =>
        DocumentHoldRelease.DeferRejection(rejection.ConvertError<Hold>(), command, command.DocumentId, command.HoldId, lineageId, reasonCode, hold);
}
