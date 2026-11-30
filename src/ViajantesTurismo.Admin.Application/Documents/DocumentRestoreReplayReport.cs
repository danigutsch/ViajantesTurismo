namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Counts only: what a disposition history replay changed in a restored database.</summary>
/// <param name="Applied">The entries whose change the restore lacked and now has.</param>
/// <param name="AlreadyApplied">The entries whose change the restore already had.</param>
/// <param name="AlreadyPresent">The covered entries the restore's own history already held.</param>
/// <param name="BeyondWatermark">The entries after the watermark, left for a replay under a later watermark.</param>
/// <param name="CompleteThrough">The completeness point of the watermark that bounded the replay.</param>
public sealed record DocumentRestoreReplayReport(
    int Applied,
    int AlreadyApplied,
    int AlreadyPresent,
    int BeyondWatermark,
    DateTimeOffset CompleteThrough)
{
    /// <summary>
    /// Gets the recorded finalizations the restore could not reproduce. Each left its revision unfinalized; regenerate
    /// those documents.
    /// </summary>
    public int RegenerationRequired
    {
        get; init;
    }
}
