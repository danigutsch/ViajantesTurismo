using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Upload store that finds the image already stored for every upload.</summary>
/// <param name="existing">The image stored by the earlier identical upload.</param>
internal sealed class ExistingImageUploadStore(PublicMediaImage existing) : IMediaImageUploadStore
{
    private readonly List<string> fingerprints = [];

    /// <summary>Gets the upload fingerprints searched so far.</summary>
    public IReadOnlyList<string> Fingerprints => fingerprints;

    /// <summary>Gets how many images were added.</summary>
    public int SaveCount
    {
        get; private set;
    }

    /// <inheritdoc />
    public ValueTask<int> CountByTour(Guid catalogTourId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(existing.BelongsToTour(catalogTourId) ? 1 : 0);
    }

    /// <inheritdoc />
    public ValueTask<PublicMediaImage?> FindExisting(Guid imageId, string fingerprint, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        fingerprints.Add(fingerprint);
        return ValueTask.FromResult<PublicMediaImage?>(existing);
    }

    /// <inheritdoc />
    public ValueTask Add(PublicMediaImage image, string fingerprint, GalleryEditPermit? permit, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        SaveCount++;
        return ValueTask.CompletedTask;
    }
}
