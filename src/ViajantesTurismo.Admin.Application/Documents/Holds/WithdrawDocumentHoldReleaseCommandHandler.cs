using SharedKernel.DispositionHold;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>
/// Withdraws a pending hold release request and records the withdrawal in the document audit trail. The hold stays in
/// effect, and a new release can be requested under the staffing at that time. The requester and every other holder of the
/// hold permission may withdraw; the route's permission policy decides who that is. The withdrawal is recorded in the
/// disposition history, so a restore replay removes the request again.
/// </summary>
public sealed class WithdrawDocumentHoldReleaseCommandHandler(
    IDocumentHoldQuery holdQuery,
    IDispositionHoldStore holdStore,
    IDocumentHoldReleaseStore releaseStore,
    TimeProvider timeProvider,
    DocumentAuditWriter auditWriter,
    IDocumentDispositionHistoryStore history) : ICommandHandler<WithdrawDocumentHoldReleaseCommand, Result<Hold>>
{
    /// <summary>Withdraws the pending release request and returns the hold, or a typed rejection that keeps the request.</summary>
    public async ValueTask<Result<Hold>> Handle(WithdrawDocumentHoldReleaseCommand command, CancellationToken ct)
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

        var now = timeProvider.GetUtcNow();
        var withdrawn = request.Withdraw(command.AuditContext.ActorId, now);
        if (withdrawn.IsFailure)
        {
            var reason = withdrawn.Status == ResultStatus.Invalid ? DocumentAuditReasonCode.ValidationRejected : DocumentAuditReasonCode.StateConflict;
            return Reject(withdrawn, command, lineageId, reason, hold);
        }

        releaseStore.Remove(request);
        history.Add(DocumentDispositionHistoryRecords.Withdrawn(request, command.AuditContext.ActorId, now));
        var audit = await auditWriter.AddHold(
            command.AuditContext,
            DocumentAuditOperation.WithdrawHoldRelease,
            command.DocumentId,
            hold.Id,
            hold.Basis.ToString(),
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.ManualHoldReleaseWithdrawal,
            ct);
        return audit.IsFailure ? audit.ConvertError<Hold>() : Result.Ok(hold);
    }

    private static Result<Hold> Reject(
        Result rejection,
        WithdrawDocumentHoldReleaseCommand command,
        Guid? lineageId,
        DocumentAuditReasonCode reasonCode,
        Hold? hold = null) =>
        DocumentHoldRelease.DeferRejection(rejection.ConvertError<Hold>(), command, command.DocumentId, command.HoldId, lineageId, reasonCode, hold);
}
