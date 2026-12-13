using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Plans and applies a disposition history replay against a restored database, staging every applied entry and the
/// bounding watermark in the restore's own history. The caller runs the replay in a transaction, saves the staged entries and
/// commits only after a success.
/// </summary>
internal static class DocumentRestoreReplay
{
    /// <summary>Applies the pending entries of <paramref name="authoritative" /> in the order they occurred.</summary>
    /// <param name="history">The history of the restored database.</param>
    /// <param name="target">The replay operations of the restored database.</param>
    /// <param name="backupPoint">The backup's recovery point.</param>
    /// <param name="authoritative">The history read from the source of record or from its export.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>What the replay did, the refusal of its plan, or the conflict of a restore that contradicts the history.</returns>
    public static async Task<Result<DocumentRestoreReplayRun>> Run(
        IDocumentDispositionHistoryStore history,
        IDocumentRestoreReplayTarget target,
        DateTimeOffset backupPoint,
        DocumentDispositionHistorySnapshot authoritative,
        CancellationToken ct)
    {
        var restored = await history.ReadRestored([.. authoritative.Entries.Select(entry => entry.Id)], authoritative.Since, ct);
        var planned = DocumentRestoreReplayPlan.Create(backupPoint, authoritative, restored);
        if (planned.IsFailure)
        {
            return planned.ConvertError<DocumentRestoreReplayPlan, DocumentRestoreReplayRun>();
        }

        var plan = planned.Value;
        var outcomes = new List<(DocumentDispositionKind Kind, DocumentReplayOutcome Outcome)>(plan.Pending.Count);
        var regenerationLineages = new List<Guid>();
        foreach (var entry in plan.Pending)
        {
            var outcome = await entry.ApplyTo(target, ct);
            if (outcome == DocumentReplayOutcome.Missing)
            {
                return DocumentDispositionHistoryErrors.ReplayInconsistent().ConvertError<DocumentRestoreReplayRun>();
            }

            outcomes.Add((entry.Kind, outcome));
            if (outcome == DocumentReplayOutcome.RegenerationRequired && entry.DocumentLineageId is { } lineageId && !regenerationLineages.Contains(lineageId))
            {
                regenerationLineages.Add(lineageId);
            }

            history.Add(entry);
        }

        await target.SaveDocuments(ct);
        if (plan.ShouldCopyWatermark)
        {
            history.Add(plan.Watermark);
        }

        var report = new DocumentRestoreReplayReport(
            outcomes.Count(applied => applied.Outcome == DocumentReplayOutcome.Applied),
            outcomes.Count(applied => applied.Outcome == DocumentReplayOutcome.AlreadyApplied),
            plan.AlreadyPresentCount,
            plan.BeyondWatermarkCount,
            plan.Watermark.CompleteThrough)
        {
            RegenerationRequired = outcomes.Count(applied => applied.Outcome == DocumentReplayOutcome.RegenerationRequired),
        };
        return Result.Ok(new DocumentRestoreReplayRun(report, outcomes, regenerationLineages));
    }
}
