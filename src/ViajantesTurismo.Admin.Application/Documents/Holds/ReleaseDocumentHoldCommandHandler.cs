using SharedKernel.DispositionHold;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>
/// Requests the release of a disposition hold and records the request or the rejection in the document audit trail. With
/// one active staff member the sole Admin's request releases the hold at once. With two or more, the hold stays in effect
/// until a different active member approves the request through <see cref="ApproveDocumentHoldReleaseCommandHandler" />.
/// Every request is recorded in the disposition history, so a restore replay can make a pending one pending again.
/// </summary>
public sealed class ReleaseDocumentHoldCommandHandler(
    IDocumentHoldQuery holdQuery,
    IDispositionHoldStore holdStore,
    IDocumentHoldReleaseStore releaseStore,
    StaffingReader staffing,
    TimeProvider timeProvider,
    DocumentAuditWriter auditWriter,
    IDocumentDispositionHistoryStore history) : ICommandHandler<ReleaseDocumentHoldCommand, Result<Hold>>
{
    /// <summary>Releases the hold, or records a pending request, and returns it; a released or already requested hold is a conflict.</summary>
    public async ValueTask<Result<Hold>> Handle(ReleaseDocumentHoldCommand command, CancellationToken ct)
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
            return DocumentHoldRelease.DeferRejection(DocumentErrors.DocumentNotFound().ConvertError<Hold>(), command, command.DocumentId, command.HoldId, null, DocumentAuditReasonCode.DocumentNotFound);
        }

        var hold = await holdStore.Find(command.HoldId, ct);
        if (hold is null || hold.Scope != DocumentHoldScopes.ForLineage(lineageId.Value))
        {
            return DocumentHoldRelease.DeferRejection(DocumentHoldErrors.HoldNotFound().ConvertError<Hold>(), command, command.DocumentId, command.HoldId, lineageId, DocumentAuditReasonCode.HoldNotFound);
        }

        var releasable = await CheckReleasable(command.RequestId, hold, ct);
        if (releasable.IsFailure)
        {
            return DocumentHoldRelease.DeferRejection(releasable.ConvertError<Hold>(), command, command.DocumentId, command.HoldId, lineageId, DocumentAuditReasonCode.StateConflict, hold);
        }

        var reason = DocumentHoldRelease.ValidateReasonCode(command.ReasonCode);
        if (reason.IsFailure)
        {
            return DocumentHoldRelease.DeferRejection(reason.ConvertError<Hold>(), command, command.DocumentId, command.HoldId, lineageId, DocumentAuditReasonCode.ValidationRejected, hold);
        }

        var now = timeProvider.GetUtcNow();
        var activeStaff = await staffing.ForDecision(command.AuditContext.ActorId, ct);
        var request = DocumentHoldReleaseRequest.Request(command.RequestId, hold.Id, lineageId.Value, command.AuditContext.ActorId, command.ReasonCode, now, activeStaff);
        if (request.IsFailure)
        {
            return DocumentHoldRelease.DeferRejection(request.ConvertError<DocumentHoldReleaseRequest, Hold>(), command, command.DocumentId, command.HoldId, lineageId, DocumentAuditReasonCode.ValidationRejected, hold);
        }

        releaseStore.Add(request.Value);
        history.Add(DocumentDispositionHistoryRecords.Proposed(request.Value));
        if (request.Value.IsPending)
        {
            var proposal = await auditWriter.AddHold(
                command.AuditContext,
                DocumentAuditOperation.ProposeHoldRelease,
                command.DocumentId,
                hold.Id,
                hold.Basis.ToString(),
                DocumentAuditOutcome.Succeeded,
                DocumentAuditReasonCode.ManualHoldReleaseProposal,
                ct);
            return proposal.IsFailure ? proposal.ConvertError<Hold>() : Result.Ok(hold);
        }

        return await DocumentHoldRelease.Complete(hold, request.Value, command.DocumentId, command.AuditContext, auditWriter, history, ct);
    }

    private async Task<Result> CheckReleasable(Guid requestId, Hold hold, CancellationToken ct)
    {
        if (await releaseStore.Exists(requestId, ct))
        {
            return CreationErrors.AlreadyCreated();
        }

        if (hold.IsReleased)
        {
            return DocumentHoldErrors.HoldAlreadyReleased();
        }

        return await releaseStore.FindPending(hold.Id, ct) is null ? Result.Ok() : DocumentHoldErrors.ReleaseAlreadyRequested();
    }
}
