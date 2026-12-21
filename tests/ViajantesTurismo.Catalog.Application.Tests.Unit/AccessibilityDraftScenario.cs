using SharedKernel.Testing.AI;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>A ready image with its stores and its text generator, in the state where draft generation starts.</summary>
internal sealed class AccessibilityDraftScenario
{
    private AccessibilityDraftScenario(PublicMediaImage image, InMemoryObjectStore objectStore, TestImageTextGenerator generator)
    {
        Image = image;
        ImageStore = new InMemoryPublicMediaImageStore(image);
        ObjectStore = objectStore;
        Generator = generator;
    }

    /// <summary>Gets the image that the draft is generated for.</summary>
    public PublicMediaImage Image
    {
        get;
    }

    /// <summary>Gets the store that keeps the image after the draft is saved.</summary>
    public InMemoryPublicMediaImageStore ImageStore
    {
        get;
    }

    /// <summary>Gets the object store that holds, or fails to hold, the image source.</summary>
    public InMemoryObjectStore ObjectStore
    {
        get;
    }

    /// <summary>Gets the generator that the service asks for text.</summary>
    public TestImageTextGenerator Generator
    {
        get;
    }

    /// <summary>Gets the image as the caller read it, with an unrestricted permit to change it.</summary>
    public MediaImageEdit Edit => new(Image, GalleryEditPermit.Unrestricted);

    /// <summary>Creates the service over the scenario stores and generator.</summary>
    public MediaImageAccessibilityDraftService CreateService() => new(ImageStore, ObjectStore, Generator);

    /// <summary>Creates the service over the scenario stores and generator with the given clock.</summary>
    /// <param name="timeProvider">The clock that stamps the pending draft.</param>
    public MediaImageAccessibilityDraftService ServiceWithClock(TimeProvider timeProvider) =>
        new(ImageStore, ObjectStore, Generator, timeProvider);

    /// <summary>Creates the service over the scenario stores and generator with the given generation provenance.</summary>
    /// <param name="provenance">The provenance that the service reports for the generation.</param>
    public MediaImageAccessibilityDraftService ServiceWithProvenance(MediaImageAccessibilityGenerationProvenance provenance) =>
        new(ImageStore, ObjectStore, Generator, provenance: provenance);

    /// <summary>Starts with the one-byte JPEG source stored under the image source key.</summary>
    /// <param name="generator">The generator that answers the service.</param>
    public static AccessibilityDraftScenario SourceStored(TestImageTextGenerator generator)
    {
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), imageId: Guid.CreateVersion7());
        var scenario = new AccessibilityDraftScenario(image, MediaObjectStoreTestFactory.Create(), generator);
        scenario.ObjectStore.Seed(image.SourceObjectKey, [1], "image/jpeg", "sha256:abc");

        return scenario;
    }

    /// <summary>Starts with a three-byte JPEG source stored under the key of an image whose alt text is <c>Existing alt</c>.</summary>
    /// <param name="generator">The generator that answers the service.</param>
    public static AccessibilityDraftScenario SourceStoredForImageWithExistingAltText(TestImageTextGenerator generator)
    {
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), imageId: Guid.CreateVersion7(), altText: "Existing alt");
        var scenario = new AccessibilityDraftScenario(image, MediaObjectStoreTestFactory.Create(), generator);
        scenario.ObjectStore.Seed(image.SourceObjectKey, [1, 2, 3], "image/jpeg", "sha256:abc");

        return scenario;
    }

    /// <summary>Starts with an empty object store, so the image source is not there.</summary>
    /// <param name="generator">The generator that answers the service.</param>
    public static AccessibilityDraftScenario NoSourceObject(TestImageTextGenerator generator)
    {
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), imageId: Guid.CreateVersion7());

        return new AccessibilityDraftScenario(image, MediaObjectStoreTestFactory.Create(), generator);
    }

    /// <summary>Starts with an empty object store whose next read fails with the exception.</summary>
    /// <param name="generator">The generator that answers the service.</param>
    /// <param name="failure">The exception that the next read throws.</param>
    public static AccessibilityDraftScenario SourceReadFails(TestImageTextGenerator generator, Exception failure)
    {
        var scenario = NoSourceObject(generator);
        scenario.ObjectStore.FailNext(ObjectStoreOperation.OpenRead, failure);

        return scenario;
    }
}
