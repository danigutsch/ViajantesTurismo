using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Media;

/// <summary>Saves a review of another editor right after the caller reads an image.</summary>
/// <param name="inner">The store that serves the caller.</param>
/// <param name="editor">The store of the other editor.</param>
/// <param name="text">The alternative text of the review.</param>
internal sealed class ReviewOnImageReadStore(
    IPublicMediaImageStore inner, IPublicMediaImageStore editor, string text) : IPublicMediaImageStore
{
    /// <inheritdoc />
    public async ValueTask<PublicMediaImage?> GetImage(Guid imageId, CancellationToken ct)
    {
        var image = await inner.GetImage(imageId, ct);
        var reviewed = await editor.GetImage(imageId, ct);
        var review = reviewed.ShouldNotBeNull().SetReviewedAccessibilityText(PublicContentCultures.Supported.Default, text, null, isDecorative: false);
        review.IsSuccess.ShouldBeTrue();
        await editor.Upsert(reviewed, GalleryEditPermit.Unrestricted, ct);
        return image;
    }

    /// <inheritdoc />
    public async ValueTask<PublicMediaImage> Upsert(PublicMediaImage image, GalleryEditPermit permit, CancellationToken ct) => await inner.Upsert(image, permit, ct);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<PublicMediaImage>> ListByTour(Guid catalogTourId, CancellationToken ct) => await inner.ListByTour(catalogTourId, ct);

    /// <inheritdoc />
    public async ValueTask<PublicMediaImage?> GetNextPendingReviewByTour(Guid catalogTourId, CancellationToken ct) =>
        await inner.GetNextPendingReviewByTour(catalogTourId, ct);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyDictionary<Guid, IReadOnlyList<PublicMediaImage>>> ListByTours(
        IReadOnlyCollection<Guid> catalogTourIds, CancellationToken ct) => await inner.ListByTours(catalogTourIds, ct);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>> ListReferencedObjectKeys(CancellationToken ct) => await inner.ListReferencedObjectKeys(ct);
}
