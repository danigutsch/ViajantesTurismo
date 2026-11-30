using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Replays the authoritative disposition history into a restored database so purged and erased records stay removed and
/// holds match the source of record. A recorded finalization the restore cannot reproduce is counted and left for
/// regeneration. The replay copies every applied entry and the bounding watermark into the restore's own
/// history, so a repeated replay changes nothing. Run it before document maintenance resumes on the restore.
/// </summary>
public sealed class ReplayDocumentDispositionHistoryCommandHandler(
    IDocumentDispositionHistoryStore history,
    IDocumentRestoreReplayTarget target,
    IUnitOfWork unitOfWork) : ICommandHandler<ReplayDocumentDispositionHistoryCommand, Result<DocumentRestoreReplayReport>>
{
    /// <summary>
    /// Applies the pending entries in the order they occurred and saves them with the watermark in one save. A refused plan
    /// or a restore that lacks a released hold changes and saves nothing.
    /// </summary>
    public async ValueTask<Result<DocumentRestoreReplayReport>> Handle(ReplayDocumentDispositionHistoryCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Authoritative);

        var authoritative = command.Authoritative;
        var restored = await history.ReadRestored([.. authoritative.Entries.Select(entry => entry.Id)], authoritative.Since, ct);
        var planned = DocumentRestoreReplayPlan.Create(command.BackupPoint, authoritative, restored);
        if (planned.IsFailure)
        {
            return planned.ConvertError<DocumentRestoreReplayPlan, DocumentRestoreReplayReport>();
        }

        var plan = planned.Value;
        var applied = 0;
        var alreadyApplied = 0;
        var regenerationRequired = 0;
        foreach (var entry in plan.Pending)
        {
            var outcome = await entry.ApplyTo(target, ct);
            if (outcome == DocumentReplayOutcome.Missing)
            {
                return DocumentDispositionHistoryErrors.ReplayInconsistent().ConvertError<DocumentRestoreReplayReport>();
            }

            applied += outcome == DocumentReplayOutcome.Applied ? 1 : 0;
            alreadyApplied += outcome == DocumentReplayOutcome.AlreadyApplied ? 1 : 0;
            regenerationRequired += outcome == DocumentReplayOutcome.RegenerationRequired ? 1 : 0;
            history.Add(entry);
        }

        if (plan.ShouldCopyWatermark)
        {
            history.Add(plan.Watermark);
        }

        await unitOfWork.SaveEntities(ct);
        return Result.Ok(new DocumentRestoreReplayReport(
            applied, alreadyApplied, plan.AlreadyPresentCount, plan.BeyondWatermarkCount, plan.Watermark.CompleteThrough)
        {
            RegenerationRequired = regenerationRequired,
        });
    }
}
