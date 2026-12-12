using Microsoft.AspNetCore.Authorization;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Api.Media;

/// <summary>Opens and saves an edit of one stored photo, with the checks that every edit needs.</summary>
/// <param name="images">The photo store.</param>
/// <param name="gallery">Checks whether the caller may change the galleries of the photo.</param>
/// <param name="authorization">Checks whether the caller may publish.</param>
internal sealed class MediaImageEdits(IPublicMediaImageStore images, CatalogGalleryMutationGuard gallery, IAuthorizationService authorization)
{
    /// <summary>Reads the photo for an edit.</summary>
    /// <param name="id">The photo.</param>
    /// <param name="isExpectedVersion">Returns whether the caller read the stored version.</param>
    /// <param name="context">The request of the caller.</param>
    /// <param name="ct">Cancels the reads.</param>
    /// <returns>The edit. Otherwise that the photo is missing, that the caller may not change it, or that it changed after the caller read it.</returns>
    public async Task<Result<MediaImageEdit>> Open(Guid id, Func<long, bool> isExpectedVersion, HttpContext context, CancellationToken ct)
    {
        var image = await images.GetImage(id, ct).ConfigureAwait(false);
        if (image is null)
        {
            return Result.NotFound<MediaImageEdit>("Media image was not found.");
        }

        var canPublish = (await authorization.AuthorizeAsync(context.User, CatalogAuthorization.CatalogPublish).ConfigureAwait(false)).Succeeded;
        var permit = await gallery.Check([.. image.TourLinks.Select(link => link.CatalogTourId)], canPublish, ct).ConfigureAwait(false);
        if (permit.IsFailure)
        {
            return permit.ConvertError<GalleryEditPermit, MediaImageEdit>();
        }

        return isExpectedVersion(image.Version)
            ? Result.Ok(new MediaImageEdit(image, permit.Value))
            : MediaImageEdit.ChangedSinceRead().ConvertError<MediaImageEdit>();
    }

    /// <summary>Saves the changed photo.</summary>
    /// <param name="edit">The edit that <see cref="Open"/> returned.</param>
    /// <param name="ct">Cancels the save.</param>
    /// <returns>The stored photo with its new version, or a conflict when the photo or its tour changed.</returns>
    public async ValueTask<Result<PublicMediaImage>> Save(MediaImageEdit edit, CancellationToken ct) =>
        await edit.SaveTo(images, ct).ConfigureAwait(false);
}
