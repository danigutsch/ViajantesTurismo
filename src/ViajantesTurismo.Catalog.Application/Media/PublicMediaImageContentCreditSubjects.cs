using SharedKernel.ContentRights;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>Confirms that the image that a content credit names exists in the Catalog media library.</summary>
/// <param name="images">The image store.</param>
internal sealed class PublicMediaImageContentCreditSubjects(IPublicMediaImageStore images) : IContentCreditSubjects
{
    /// <inheritdoc />
    public async ValueTask<bool> Exists(Guid subjectId, CancellationToken ct) =>
        await images.GetImage(subjectId, ct).ConfigureAwait(false) is not null;
}
