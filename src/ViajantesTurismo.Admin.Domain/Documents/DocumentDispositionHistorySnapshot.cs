namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>The authoritative disposition history read for a restore replay: every entry since a point and the latest watermark.</summary>
/// <param name="Since">The earliest occurrence instant the snapshot includes.</param>
/// <param name="Entries">Every entry that occurred at or after <paramref name="Since" />.</param>
/// <param name="Watermark">The latest completeness watermark, or null when none was recorded.</param>
public sealed record DocumentDispositionHistorySnapshot(
    DateTimeOffset Since,
    IReadOnlyList<DocumentDispositionEntry> Entries,
    DocumentDispositionWatermark? Watermark)
{
    /// <summary>Returns where a snapshot for <paramref name="backupPoint" /> must start to include entries that committed after the backup.</summary>
    /// <param name="backupPoint">The backup's recovery point.</param>
    /// <returns>The backup point minus the settling period.</returns>
    public static DateTimeOffset StartFor(DateTimeOffset backupPoint) => backupPoint - DocumentDispositionLimits.WatermarkSettlingPeriod;
}
