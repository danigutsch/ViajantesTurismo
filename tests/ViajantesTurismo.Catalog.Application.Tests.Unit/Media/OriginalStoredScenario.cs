using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>
/// Wires the handler that turns a stored original into public variants over in-memory stores, with the original
/// already uploaded. Named mutations change the image store before the first use of <see cref="Handler"/>.
/// </summary>
internal sealed class OriginalStoredScenario
{
    private readonly string sourceObjectKey;
    private IPublicMediaImageStore? imageStoreOverride;
    private MediaImageOriginalStoredIntegrationHandler? handler;

    private OriginalStoredScenario(PublicMediaImage image, string sourceObjectKey)
    {
        this.sourceObjectKey = sourceObjectKey;
        Images = new InMemoryPublicMediaImageStore(image);
    }

    /// <summary>Gets the identifier of the image whose original was stored.</summary>
    internal Guid MediaImageId => Images.Current.Id;

    /// <summary>Gets the object store that holds the original and receives the variants.</summary>
    internal InMemoryObjectStore ObjectStore { get; } = MediaObjectStoreTestFactory.Create();

    /// <summary>Gets the image store that holds the image metadata.</summary>
    internal InMemoryPublicMediaImageStore Images
    {
        get;
    }

    /// <summary>Gets the handler under test, built from the stores as they are at the first read.</summary>
    internal MediaImageOriginalStoredIntegrationHandler Handler =>
        handler ??= new MediaImageOriginalStoredIntegrationHandler(ObjectStore, imageStoreOverride ?? Images);

    /// <summary>Creates a scenario whose pending image has a JPEG original of the given size stored as <c>uploads/original.jpg</c>.</summary>
    internal static OriginalStoredScenario WithJpegOriginal(uint width, uint height)
    {
        var content = CatalogTestImages.CreateJpeg(width, height);
        var scenario = new OriginalStoredScenario(
            PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), content.Length), "uploads/original.jpg");
        scenario.ObjectStore.Seed(scenario.sourceObjectKey, content, "image/jpeg");
        return scenario;
    }

    /// <summary>Creates a scenario whose pending image has an original that is not an image, stored as <c>uploads/not-image.bin</c>.</summary>
    internal static OriginalStoredScenario WithUnreadableOriginal()
    {
        var scenario = new OriginalStoredScenario(
            PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 3), "uploads/not-image.bin");
        scenario.ObjectStore.Seed(scenario.sourceObjectKey, [0x01, 0x02, 0x03], "application/octet-stream");
        return scenario;
    }

    /// <summary>Creates a scenario whose image is already ready with a variant and whose original is not an image.</summary>
    internal static OriginalStoredScenario ReadyWithUnreadableOriginal()
    {
        var scenario = new OriginalStoredScenario(
            PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), Guid.CreateVersion7()), "uploads/not-image.bin");
        scenario.ObjectStore.Seed(scenario.sourceObjectKey, [0x01, 0x02, 0x03], "application/octet-stream");
        return scenario;
    }

    /// <summary>Makes saving the image metadata throw the exception.</summary>
    internal void SavingImagesThrows(Exception exception) => imageStoreOverride = new ThrowingPublicMediaImageStore(Images.Current, exception);

    /// <summary>Makes saving the image metadata cancel the given request.</summary>
    internal void SavingImagesCancels(CancellationTokenSource cancellation) => imageStoreOverride = new CancelingPublicMediaImageStore(Images.Current, cancellation);

    /// <summary>Creates the notification that the original was stored, for the given processing version.</summary>
    internal MediaImageOriginalStoredIntegrationEvent Notification(int processingVersion = 1) =>
        new(Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), MediaImageId, sourceObjectKey, processingVersion);
}
