using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>The order in which management reads show the photos of a tour.</summary>
internal static class GalleryPhotoOrder
{
    /// <summary>Reads the photos that the gallery of a tour shows, in their order. A tour that is not projected has none.</summary>
    public static async Task<Guid[]> ReadGalleryOrder(this CatalogDbContext dbContext, Guid catalogTourId, CancellationToken ct) =>
        await dbContext.CatalogTourReadModels
            .Where(tour => tour.CatalogTourId == catalogTourId)
            .Select(tour => tour.GalleryPhotoIds)
            .SingleOrDefaultAsync(ct)
            .ConfigureAwait(false) ?? [];

    /// <summary>Puts the photos of the gallery first, in its order. Version 7 identifiers put the other photos in the order of their upload.</summary>
    public static IQueryable<PublicMediaImage> InGalleryOrder(this IQueryable<PublicMediaImage> photos, Guid[] gallery) =>
        photos
            .OrderByDescending(photo => gallery.Contains(photo.Id))
            .ThenBy(photo => Array.IndexOf(gallery, photo.Id))
            .ThenBy(photo => photo.Id);
}
