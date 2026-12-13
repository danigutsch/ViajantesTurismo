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
    /// Applies the pending entries in the order they occurred and saves them with the watermark in one transaction. A refused plan
    /// or a restore that lacks a released hold changes and saves nothing.
    /// </summary>
    public async ValueTask<Result<DocumentRestoreReplayReport>> Handle(ReplayDocumentDispositionHistoryCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Authoritative);

        var run = await DocumentRestoreReplay.Run(history, target, command.BackupPoint, command.Authoritative, ct);
        if (run.IsFailure)
        {
            return run.ConvertError<DocumentRestoreReplayRun, DocumentRestoreReplayReport>();
        }

        await unitOfWork.SaveEntities(ct);
        return Result.Ok(run.Value.Report);
    }
}
