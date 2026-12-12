using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Serves each tour projection once and reports it missing on every later read, as when it is removed between two reads.</summary>
internal sealed class VanishingCatalogTourReadModelStore(ICatalogTourReadModelStore inner) : ICatalogTourReadModelStore
{
    private readonly HashSet<Guid> _served = [];

    /// <inheritdoc />
    public async ValueTask UpsertDraft(CatalogTourDraftReadModel tour, CancellationToken ct) => await inner.UpsertDraft(tour, ct);

    /// <inheritdoc />
    public async ValueTask<CatalogTourDraftReadModel?> UpdatePresentation(
        Guid catalogTourId,
        CatalogTourPresentationUpdate update,
        long streamVersion,
        long position,
        DateTimeOffset updatedAt,
        CancellationToken ct) => await inner.UpdatePresentation(catalogTourId, update, streamVersion, position, updatedAt, ct);

    /// <inheritdoc />
    public async ValueTask<CatalogTourDraftReadModel?> SetPublicationStatus(
        Guid catalogTourId,
        bool isPublished,
        long streamVersion,
        long position,
        DateTimeOffset updatedAt,
        CancellationToken ct) => await inner.SetPublicationStatus(catalogTourId, isPublished, streamVersion, position, updatedAt, ct);

    /// <inheritdoc />
    public async ValueTask<CatalogTourDraftReadModel?> GetTour(Guid catalogTourId, CancellationToken ct) =>
        _served.Add(catalogTourId) ? await inner.GetTour(catalogTourId, ct) : null;

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<CatalogTourDraftReadModel>> ListTours(CancellationToken ct) => await inner.ListTours(ct);

    /// <inheritdoc />
    public async ValueTask<CatalogTourDraftReadModel?> GetPublishedTourBySlug(string slug, CancellationToken ct) =>
        await inner.GetPublishedTourBySlug(slug, ct);

    /// <inheritdoc />
    public async ValueTask<CatalogTourDraftReadModel?> UpdateGallery(
        CatalogTourGalleryChanged gallery, long streamVersion, long position, DateTimeOffset updatedAt, CancellationToken ct) =>
        await inner.UpdateGallery(gallery, streamVersion, position, updatedAt, ct);

    /// <inheritdoc />
    public async ValueTask<bool> AdvanceStreamVersion(Guid catalogTourId, long streamVersion, CancellationToken ct) =>
        await inner.AdvanceStreamVersion(catalogTourId, streamVersion, ct);
}
