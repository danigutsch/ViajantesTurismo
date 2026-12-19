using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// Decides which authoritative disposition changes a restored database must replay so purged and erased records stay
/// removed and holds match the source. It refuses when the history cannot be proven complete at the backup point, and it
/// leaves entries beyond the watermark unapplied and counted.
/// </summary>
public sealed class DocumentRestoreReplayPlan
{
    private DocumentRestoreReplayPlan(
        IReadOnlyList<DocumentDispositionEntry> pending,
        int alreadyPresentCount,
        int beyondWatermarkCount,
        DocumentDispositionWatermark watermark,
        bool shouldCopyWatermark)
    {
        Pending = pending;
        AlreadyPresentCount = alreadyPresentCount;
        BeyondWatermarkCount = beyondWatermarkCount;
        Watermark = watermark;
        ShouldCopyWatermark = shouldCopyWatermark;
    }

    /// <summary>Gets the covered entries the restore lacks, in the order they occurred.</summary>
    public IReadOnlyList<DocumentDispositionEntry> Pending
    {
        get;
    }

    /// <summary>Gets how many covered entries the restore already holds.</summary>
    public int AlreadyPresentCount
    {
        get;
    }

    /// <summary>Gets how many entries occurred after the watermark and are not applied until a later watermark covers them.</summary>
    public int BeyondWatermarkCount
    {
        get;
    }

    /// <summary>Gets the watermark that bounds the replay.</summary>
    public DocumentDispositionWatermark Watermark
    {
        get;
    }

    /// <summary>Gets whether the restore must also record the watermark because it holds no equal or later one.</summary>
    public bool ShouldCopyWatermark
    {
        get;
    }

    /// <summary>Plans the replay of <paramref name="authoritative" /> into a restore taken at <paramref name="backupPoint" />.</summary>
    /// <param name="backupPoint">The backup's recovery point, from the backup's own metadata.</param>
    /// <param name="authoritative">The authoritative history read from the source of record.</param>
    /// <param name="restored">What the restored database already holds.</param>
    /// <returns>The plan, or the reason the replay must not run.</returns>
    public static Result<DocumentRestoreReplayPlan> Create(
        DateTimeOffset backupPoint,
        DocumentDispositionHistorySnapshot authoritative,
        DocumentRestoredHistory restored)
    {
        ArgumentNullException.ThrowIfNull(authoritative);
        ArgumentNullException.ThrowIfNull(restored);

        if (authoritative.Watermark is not { } watermark)
        {
            return DocumentDispositionHistoryErrors.WatermarkMissing().ConvertError<DocumentRestoreReplayPlan>();
        }

        if (!watermark.Covers(backupPoint))
        {
            return DocumentDispositionHistoryErrors.WatermarkDoesNotCoverBackupPoint().ConvertError<DocumentRestoreReplayPlan>();
        }

        // WHY: History that ends before the completeness point the restore already records is an older copy; replaying it would
        // present a stale export as the source of record.
        if (restored.Watermark is { } held && held.CompleteThrough > watermark.CompleteThrough)
        {
            return DocumentDispositionHistoryErrors.AuthoritativeHistoryOlderThanRestore().ConvertError<DocumentRestoreReplayPlan>();
        }

        // WHY: A stated backup point later than the real one must not hide entries the restore lacks, so the snapshot also reaches
        // back before the newest entry the restore holds.
        var earliestNeeded = restored.NewestEntryAt is { } newest && newest < backupPoint ? newest : backupPoint;
        if (authoritative.Since > DocumentDispositionHistorySnapshot.StartFor(earliestNeeded))
        {
            return DocumentDispositionHistoryErrors.SnapshotStartsTooLate().ConvertError<DocumentRestoreReplayPlan>();
        }

        if (restored.UnknownEntryCount > 0)
        {
            return DocumentDispositionHistoryErrors.RestoredHistoryUnknownToAuthority().ConvertError<DocumentRestoreReplayPlan>();
        }

        var covered = authoritative.Entries.Where(entry => watermark.Covers(entry.OccurredAt)).ToArray();
        var pending = covered
            .Where(entry => !restored.PresentEntryIds.Contains(entry.Id))
            .Order(DocumentDispositionEntry.ReplayOrder)
            .ToArray();
        return Result.Ok(new DocumentRestoreReplayPlan(
            pending,
            covered.Length - pending.Length,
            authoritative.Entries.Count - covered.Length,
            watermark,
            watermark.Supersedes(restored.Watermark)));
    }
}
