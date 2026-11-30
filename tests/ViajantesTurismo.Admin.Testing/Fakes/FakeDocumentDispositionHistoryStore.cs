using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Testing.Fakes;

/// <summary>Keeps disposition history entries and watermarks in memory; added items are visible immediately, as after a save.</summary>
public sealed class FakeDocumentDispositionHistoryStore : IDocumentDispositionHistoryStore
{
    private readonly List<DocumentDispositionEntry> _entries = [];
    private readonly List<DocumentDispositionWatermark> _watermarks = [];

    /// <summary>Gets the stored entries in insertion order.</summary>
    public IReadOnlyList<DocumentDispositionEntry> Entries => _entries.AsReadOnly();

    /// <summary>Gets the stored watermarks in insertion order.</summary>
    public IReadOnlyList<DocumentDispositionWatermark> Watermarks => _watermarks.AsReadOnly();

    /// <inheritdoc />
    public void Add(DocumentDispositionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _entries.Add(entry);
    }

    /// <inheritdoc />
    public void Add(DocumentDispositionWatermark watermark)
    {
        ArgumentNullException.ThrowIfNull(watermark);
        _watermarks.Add(watermark);
    }

    /// <inheritdoc />
    public Task<DocumentDispositionWatermark?> FindLatestWatermark(CancellationToken ct) =>
        Task.FromResult(_watermarks.OrderByDescending(watermark => watermark.CompleteThrough).FirstOrDefault());

    /// <inheritdoc />
    public Task<int> CountEntries(DateTimeOffset since, DateTimeOffset through, CancellationToken ct) =>
        Task.FromResult(_entries.Count(entry => entry.OccurredAt >= since && entry.OccurredAt <= through));

    /// <summary>Gets how many times a snapshot was read.</summary>
    public int SnapshotReadCount
    {
        get; private set;
    }

    /// <inheritdoc />
    public async Task<DocumentDispositionHistorySnapshot> ReadSnapshot(DateTimeOffset since, CancellationToken ct)
    {
        SnapshotReadCount++;
        return new(since, [.. _entries.Where(entry => entry.OccurredAt >= since)], await FindLatestWatermark(ct));
    }

    /// <inheritdoc />
    public async Task<DocumentRestoredHistory> ReadRestored(IReadOnlyCollection<Guid> entryIds, DateTimeOffset since, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entryIds);
        var present = _entries.Select(entry => entry.Id).Where(entryIds.Contains).ToHashSet();
        var unknown = _entries.Count(entry => entry.OccurredAt >= since && !entryIds.Contains(entry.Id));
        DateTimeOffset? newest = _entries.Count == 0 ? null : _entries.Max(entry => entry.OccurredAt);
        return new DocumentRestoredHistory(present, newest, unknown, await FindLatestWatermark(ct));
    }
}
