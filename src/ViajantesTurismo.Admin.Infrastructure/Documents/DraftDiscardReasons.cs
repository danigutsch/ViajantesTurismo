namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Names why Admin discards an unfinalized document revision before its retention expires.</summary>
internal static class DraftDiscardReasons
{
    /// <summary>A data subject's erasure request covers the revision.</summary>
    public const string Erasure = "subject-erasure";

    /// <summary>The disposition history records that the source of record removed the revision.</summary>
    public const string RestoreReplay = "restore-replay";
}
