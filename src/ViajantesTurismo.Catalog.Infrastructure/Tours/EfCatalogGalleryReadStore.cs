using SharedKernel.ContentRights;
using Microsoft.EntityFrameworkCore;
using SharedKernel.BuildingBlocks;
using SharedKernel.InputNormalization;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Infrastructure.Media;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Reads published tour albums and loads rendition metadata only for the requested page.</summary>
internal sealed class EfCatalogGalleryReadStore(CatalogDbContext dbContext) : ICatalogGalleryReadStore
{
    /// <inheritdoc />
    public async ValueTask<CatalogGalleryIndexDto?> ListAlbums(ContentCulture culture, string? page, CancellationToken ct)
    {
        var photos = EligiblePhotos(culture);
        var eligibleTours = EfCatalogTourReadModelStore.VisibleTours(dbContext)
            .Select(tour => new
            {
                tour.CatalogTourId,
                tour.Slug,
                tour.Title,
                tour.GalleryPhotoIds,
                tour.GalleryCoverId,
                PhotoCount = photos.Count(photo => photo.TourLinks.Any(link => link.CatalogTourId == tour.CatalogTourId)
                    && tour.GalleryPhotoIds.Contains(photo.Id))
            })
            .Where(tour => tour.PhotoCount > 0 && tour.PhotoCount <= CatalogGalleryProjection.MaxPhotos);

        var total = await eligibleTours.CountAsync(ct).ConfigureAwait(false);
        var window = PageWindow.Create(page, CatalogGalleryProjection.PageSize, total);
        if (window.IsOutOfRange)
        {
            return null;
        }

        var rows = await eligibleTours.OrderBy(tour => tour.Title).ThenBy(tour => tour.CatalogTourId)
            .Skip(window.Skip).Take(window.Take)
            .Select(tour => new
            {
                tour.CatalogTourId,
                tour.Slug,
                tour.Title,
                tour.PhotoCount,
                Cover = photos.Where(photo => photo.TourLinks.Any(link => link.CatalogTourId == tour.CatalogTourId)
                        && tour.GalleryPhotoIds.Contains(photo.Id))
                    .Select(photo => new
                    {
                        photo.Id,
                        IsSelected = photo.Id == tour.GalleryCoverId,
                        Order = Array.IndexOf(tour.GalleryPhotoIds, photo.Id)
                    })
                    .OrderByDescending(photo => photo.IsSelected)
                    .ThenBy(photo => photo.Order)
                    .ThenBy(photo => photo.Id)
                    .First()
            })
            .ToArrayAsync(ct).ConfigureAwait(false);

        var covers = await LoadPhotos(
            [.. rows.Select(tour => tour.Cover.Id).Distinct()],
            [.. rows.Select(tour => tour.CatalogTourId)],
            ct).ConfigureAwait(false);
        var coverCredits = await LoadPublishedCredits([.. covers.Keys], ct).ConfigureAwait(false);
        var albums = new List<CatalogGallerySummaryDto>(rows.Length);
        foreach (var tour in rows)
        {
            if (covers.TryGetValue(tour.Cover.Id, out var image) && image.BelongsToTour(tour.CatalogTourId)
                && CatalogGalleryProjection.MapPhoto(image, culture, tour.Cover.Order, isCover: true, coverCredits.GetValueOrDefault(image.Id)) is { } cover)
            {
                albums.Add(new CatalogGallerySummaryDto(tour.Slug, tour.Title, CatalogGalleryProjection.TitleCulture.Value, tour.PhotoCount, cover));
            }
        }

        return new CatalogGalleryIndexDto(window.Page, window.PageSize, total, albums);
    }

    /// <inheritdoc />
    public async ValueTask<CatalogGalleryAlbumDto?> GetAlbum(string slug, ContentCulture culture, string? page, CancellationToken ct)
    {
        if (!CatalogTourSlug.TryNormalize(slug, out var normalizedSlug))
        {
            return null;
        }

        var tour = await EfCatalogTourReadModelStore.VisibleToursBySlug(dbContext, normalizedSlug)
            .Select(tour => new { tour.CatalogTourId, tour.Slug, tour.Title, tour.GalleryPhotoIds, tour.GalleryCoverId })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (tour is null)
        {
            return null;
        }

        var authored = tour.GalleryPhotoIds;
        var eligible = await EligiblePhotos(culture)
            .Where(photo => photo.TourLinks.Any(link => link.CatalogTourId == tour.CatalogTourId) && authored.Contains(photo.Id))
            .Select(photo => photo.Id)
            .ToArrayAsync(ct).ConfigureAwait(false);
        var eligibleIds = eligible.ToHashSet();
        Guid[] orderedPhotoIds = [.. authored.Where(eligibleIds.Contains)];

        var published = CatalogGalleryProjection.PublishedAlbum(tour.CatalogTourId, tour.Title, tour.Slug,
            orderedPhotoIds, tour.GalleryCoverId, culture);
        if (published?.Page(page, CatalogGalleryProjection.PageSize) is not { Window.IsOutOfRange: false } albumPage)
        {
            return null;
        }

        var photos = await LoadPhotos(albumPage.PhotoIds, [tour.CatalogTourId], ct).ConfigureAwait(false);
        var credits = await LoadPublishedCredits(albumPage.PhotoIds, ct).ConfigureAwait(false);
        var output = new List<CatalogTourImageDto>(photos.Count);
        for (var index = 0; index < albumPage.PhotoIds.Count; index++)
        {
            var id = albumPage.PhotoIds[index];
            if (!photos.TryGetValue(id, out var image) || !image.BelongsToTour(tour.CatalogTourId))
            {
                continue;
            }

            var order = albumPage.Window.Skip + index;
            if (CatalogGalleryProjection.MapPhoto(image, culture, order, id == published.CoverId, credits.GetValueOrDefault(id)) is { } photo)
            {
                output.Add(photo);
            }
        }

        return new CatalogGalleryAlbumDto(published.Slug.Value, published.Title, published.Culture.Value,
            albumPage.Window.Page, albumPage.Window.PageSize, published.PhotoCount, output);
    }

    /// <inheritdoc />
    public async ValueTask<(string? ObjectKey, bool HasAccessibilityBlocker, bool IsMissingAltText)> FindPublicRendition(
        Guid imageId, int width, string contentType, CancellationToken ct)
    {
        var visibleTours = EfCatalogTourReadModelStore.VisibleTours(dbContext);
        var contentTypePattern = contentType.Trim().Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
        var row = await dbContext.PublicMediaImages.AsNoTracking()
            .Where(image => image.Id == imageId)
            .Select(image => new
            {
                image.AltText,
                image.IsDecorative,
                image.RequiresHumanReview,
                ObjectKey = image.ProcessingStatus == MediaImageProcessingStatus.Ready
                    && image.TourLinks.Any(link => visibleTours.Any(tour => tour.CatalogTourId == link.CatalogTourId
                        && tour.GalleryPhotoIds.Contains(image.Id)))
                    ? image.ResponsiveVariants
                        .Where(variant => variant.Width == width
                            && EF.Functions.ILike(EF.Functions.Collate(variant.ContentType, "C"), contentTypePattern, "\\"))
                        .OrderBy(variant => variant.SortOrder)
                        .Select(variant => variant.ObjectKey)
                        .FirstOrDefault()
                    : null
            })
            .SingleOrDefaultAsync(ct).ConfigureAwait(false);
        if (row is null)
        {
            return default;
        }

        var isMissingAltText = !row.IsDecorative && string.IsNullOrWhiteSpace(StringSanitizer.Sanitize(row.AltText));
        var hasAccessibilityBlocker = row.RequiresHumanReview || isMissingAltText;
        return (hasAccessibilityBlocker ? null : row.ObjectKey, hasAccessibilityBlocker, isMissingAltText);
    }

    // Match the aggregate's public readiness and locale policy before counting and paging in the database.
    private IQueryable<PublicMediaImage> EligiblePhotos(ContentCulture culture)
    {
        var ready = CatalogPublicMediaQueries.Ready(dbContext);
        return culture == PublicContentCultures.Supported.Default
            ? ready
            : ready.Where(photo => !photo.AccessibilityTexts.Any(text => text.Language == culture
                && (text.RequiresHumanReview || (!text.IsDecorative && string.IsNullOrWhiteSpace(text.AltText)))));
    }

    private async ValueTask<Dictionary<Guid, ContentCredit>> LoadPublishedCredits(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        return await dbContext.PhotoCredits.AsNoTracking()
            .Where(credit => ids.Contains(credit.SubjectId) && credit.Status == ContentCreditStatus.Published)
            .ToDictionaryAsync(credit => credit.SubjectId, ct).ConfigureAwait(false);
    }

    private async ValueTask<Dictionary<Guid, PublicMediaImage>> LoadPhotos(
        IReadOnlyList<Guid> ids,
        IReadOnlyList<Guid> tourIds,
        CancellationToken ct)
    {
        return await dbContext.PublicMediaImages.AsNoTracking()
            .Where(photo => ids.Contains(photo.Id))
            .Include(photo => photo.ResponsiveVariants)
            .Include(photo => photo.TourLinks.Where(link => tourIds.Contains(link.CatalogTourId)))
            .Include(photo => photo.AccessibilityTexts)
            .AsSplitQuery()
            .ToDictionaryAsync(photo => photo.Id, ct).ConfigureAwait(false);
    }
}
