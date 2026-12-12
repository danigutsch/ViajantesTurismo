using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;

/// <summary>Resolves a document to its lineage a fixed number of times and then reports it gone, as when a purge wins a race.</summary>
/// <param name="inner">The query that answers every other read.</param>
/// <param name="resolvedLookups">How many lineage lookups still find the document.</param>
internal sealed class VanishingLineageHoldQuery(IDocumentHoldQuery inner, int resolvedLookups) : IDocumentHoldQuery
{
    private int _lookups;

    /// <inheritdoc />
    public async Task<Guid?> FindLineageId(Guid documentId, CancellationToken ct) =>
        ++_lookups > resolvedLookups ? null : await inner.FindLineageId(documentId, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> FindLineageIdsOfBooking(Guid bookingId, CancellationToken ct) =>
        await inner.FindLineageIdsOfBooking(bookingId, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Hold>> ListForLineage(Guid lineageId, CancellationToken ct) =>
        await inner.ListForLineage(lineageId, ct);

    /// <inheritdoc />
    public async Task<Hold?> FindForLineage(Guid lineageId, Guid holdId, CancellationToken ct) =>
        await inner.FindForLineage(lineageId, holdId, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Hold>> Search(DocumentHoldSearch search, int skip, int take, CancellationToken ct) =>
        await inner.Search(search, skip, take, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, DocumentHoldReleaseRequest>> FindPendingReleases(IReadOnlyCollection<Guid> holdIds, CancellationToken ct) =>
        await inner.FindPendingReleases(holdIds, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, Guid>> FindCurrentDocumentIds(IReadOnlyCollection<Guid> lineageIds, CancellationToken ct) =>
        await inner.FindCurrentDocumentIds(lineageIds, ct);
}
