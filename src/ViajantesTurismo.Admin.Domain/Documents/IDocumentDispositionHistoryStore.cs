namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Persists and reads the append-only document disposition history and its completeness watermarks.</summary>
public interface IDocumentDispositionHistoryStore
{
    /// <summary>Stages an entry for insertion on the next save, in the transaction of the change it records.</summary>
    void Add(DocumentDispositionEntry entry);

    /// <summary>Stages a watermark for insertion on the next save.</summary>
    void Add(DocumentDispositionWatermark watermark);

    /// <summary>Returns the watermark with the latest completeness point, or null.</summary>
    Task<DocumentDispositionWatermark?> FindLatestWatermark(CancellationToken ct);

    /// <summary>Counts the entries that occurred from <paramref name="since" /> to <paramref name="through" />, both included, without reading them.</summary>
    Task<int> CountEntries(DateTimeOffset since, DateTimeOffset through, CancellationToken ct);

    /// <summary>Reads every entry that occurred at or after <paramref name="since" /> and the latest watermark.</summary>
    Task<DocumentDispositionHistorySnapshot> ReadSnapshot(DateTimeOffset since, CancellationToken ct);

    /// <summary>
    /// Returns which of the authoritative entry identifiers this database holds, how many of its own entries since
    /// <paramref name="since" /> are not among them, its newest entry time and its latest watermark.
    /// </summary>
    Task<DocumentRestoredHistory> ReadRestored(IReadOnlyCollection<Guid> entryIds, DateTimeOffset since, CancellationToken ct);
}
