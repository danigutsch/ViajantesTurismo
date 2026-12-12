using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Reports a watermark to the first read and none in the snapshot, as when the history changes between the two reads.</summary>
/// <param name="inner">The store that answers every other read.</param>
internal sealed class WatermarklessSnapshotHistoryStore(IDocumentDispositionHistoryStore inner) : IDocumentDispositionHistoryStore
{
    /// <inheritdoc />
    public void Add(DocumentDispositionEntry entry) => inner.Add(entry);

    /// <inheritdoc />
    public void Add(DocumentDispositionWatermark watermark) => inner.Add(watermark);

    /// <inheritdoc />
    public async Task<DocumentDispositionWatermark?> FindLatestWatermark(CancellationToken ct) => await inner.FindLatestWatermark(ct);

    /// <inheritdoc />
    public async Task<int> CountEntries(DateTimeOffset since, DateTimeOffset through, CancellationToken ct) => await inner.CountEntries(since, through, ct);

    /// <inheritdoc />
    public async Task<DocumentDispositionHistorySnapshot> ReadSnapshot(DateTimeOffset since, CancellationToken ct) =>
        await inner.ReadSnapshot(since, ct) with
        {
            Watermark = null
        };

    /// <inheritdoc />
    public async Task<DocumentRestoredHistory> ReadRestored(IReadOnlyCollection<Guid> entryIds, DateTimeOffset since, CancellationToken ct) =>
        await inner.ReadRestored(entryIds, since, ct);
}
