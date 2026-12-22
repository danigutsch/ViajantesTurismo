using SharedKernel.AI;
using SharedKernel.Testing.AI;
using SharedKernel.Testing.ObjectStorage;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>A Catalog host with one stored ready image, no source object yet, and a recording image text generator.</summary>
internal sealed class AccessibilityDraftScenario : IAsyncDisposable
{
    private WebApplicationFactory<CatalogApiMarker>? factory;
    private readonly List<HttpClient> clients = [];

    private AccessibilityDraftScenario(PublicMediaImage image, TestImageTextGenerator generator)
    {
        Image = image;
        Generator = generator;
    }

    /// <summary>The stored image.</summary>
    public PublicMediaImage Image
    {
        get;
    }

    /// <summary>The image store the host reads.</summary>
    public TestPublicMediaImageStore Images
    {
        get;
    } = new();

    /// <summary>The object store the host reads the source object from.</summary>
    public InMemoryObjectStore Objects
    {
        get;
    } = MediaObjectStoreTestFactory.Create();

    /// <summary>The generator that answers with the generated text and records its request.</summary>
    public TestImageTextGenerator Generator
    {
        get;
    }

    /// <summary>Stores a ready image whose generator answers with the given text.</summary>
    public static async Task<AccessibilityDraftScenario> ForReadyImage(
        string sourceName, string variantName, string checksum, string altText, ImageTextGenerationResult generated)
    {
        var image = PublicMediaImageTestFactory.CreateReadyImage(Guid.CreateVersion7(), sourceName, variantName, checksum, altText);
        var scenario = new AccessibilityDraftScenario(image, new TestImageTextGenerator(generated));
        await scenario.Images.Upsert(image, GalleryEditPermit.Unrestricted, TestContext.Current.CancellationToken);
        return scenario;
    }

    /// <summary>Stores a ready image whose generator fails with the given exception.</summary>
    public static async Task<AccessibilityDraftScenario> ForReadyImageWhoseGeneratorFails(
        string sourceName, string variantName, string checksum, string altText, ImageTextGenerationException failure)
    {
        var image = PublicMediaImageTestFactory.CreateReadyImage(Guid.CreateVersion7(), sourceName, variantName, checksum, altText);
        var scenario = new AccessibilityDraftScenario(
            image,
            new TestImageTextGenerator(new ImageTextGenerationResult("Generated beach alt", null)) { Exception = failure });
        await scenario.Images.Upsert(image, GalleryEditPermit.Unrestricted, TestContext.Current.CancellationToken);
        return scenario;
    }

    /// <summary>Stores the bytes as the JPEG source object of the image.</summary>
    public void SeedSourceObject(byte[] content) =>
        Objects.Seed(Image.SourceObjectKey, content, "image/jpeg", Image.Checksum);

    /// <summary>Creates a client for the host, starting the host on first use.</summary>
    public HttpClient CreateClient()
    {
        factory ??= CatalogApiTestHost.Create(Images, Objects, Generator);
        var client = factory.CreateClient();
        clients.Add(client);
        return client;
    }

    /// <summary>Disposes the clients it created and the host when it was started.</summary>
    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients)
        {
            client.Dispose();
        }

        if (factory is not null)
        {
            await factory.DisposeAsync();
        }
    }
}
