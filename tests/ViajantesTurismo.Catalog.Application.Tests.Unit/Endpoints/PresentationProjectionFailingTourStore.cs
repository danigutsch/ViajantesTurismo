using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Reads from another tour store and fails every presentation projection after its event was committed.</summary>
internal sealed class PresentationProjectionFailingTourStore(ICatalogTourReadModelStore inner) : ICatalogTourReadModelStore
{
    /// <inheritdoc />
    public async ValueTask UpsertDraft(CatalogTourDraftReadModel tour, CancellationToken ct) => await inner.UpsertDraft(tour, ct);

    /// <inheritdoc />
    public ValueTask<CatalogTourDraftReadModel?> UpdatePresentation(
        Guid catalogTourId,
        CatalogTourPresentationUpdate update,
        long streamVersion,
        long position,
        DateTimeOffset updatedAt,
        CancellationToken ct) => throw new InvalidOperationException("Simulated presentation projection failure.");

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
        await inner.GetTour(catalogTourId, ct);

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
