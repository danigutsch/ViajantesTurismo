using SharedKernel.ObjectStorage;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Infrastructure.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class LocalMediaObjectStoreTests
{
    [Fact]
    public async Task Put_writes_object_under_configured_media_root()
    {
        // Arrange
        using var directory = new TemporaryDirectory();
        await using var content = new MemoryStream([1, 2, 3]);
        var store = LocalMediaObjectStorage.CreateStore(new LocalMediaObjectStorageOptions
        {
            RootPath = directory.Path,
            PublicBaseUri = new Uri("https://cdn.example/media/")
        });

        // Act
        var result = await store.Put(
            new ObjectWriteRequest("images/tour/photo.jpg", content, "image/jpeg", 3, "sha256:039058C6F2C0CB492C533B0A4D14EF77CC0F78ABCCCED5287D84A1A2011CFB81"),
            TestContext.Current.CancellationToken);

        // Assert
        var savedPath = Path.Combine(directory.Path, "images", "tour", "photo.jpg");
        File.Exists(savedPath).ShouldBe(true);
        result.ObjectKey.ShouldBe("images/tour/photo.jpg");
        result.PublicUri.ShouldBe(new Uri("https://cdn.example/media/images/tour/photo.jpg"));
    }

    [Fact]
    public async Task OpenRead_returns_stored_object_content()
    {
        // Arrange
        using var directory = new TemporaryDirectory();
        var objectPath = Path.Combine(directory.Path, "images", "tour", "photo.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(objectPath) ?? directory.Path);
        await File.WriteAllBytesAsync(objectPath, [1, 2, 3], TestContext.Current.CancellationToken);
        var store = LocalMediaObjectStorage.CreateStore(new LocalMediaObjectStorageOptions { RootPath = directory.Path });

        // Act
        using var result = await store.OpenRead("images/tour/photo.jpg", TestContext.Current.CancellationToken);

        // Assert
        result.ObjectKey.ShouldBe("images/tour/photo.jpg");
        result.ContentType.ShouldBe("image/jpeg");
        result.Length.ShouldBe(3);
        using var content = new MemoryStream();
        await result.Content.CopyToAsync(content, TestContext.Current.CancellationToken);
        content.ToArray().ShouldBe([1, 2, 3]);
    }

    [Fact]
    public async Task Put_escapes_public_URI_segments()
    {
        // Arrange
        using var directory = new TemporaryDirectory();
        await using var content = new MemoryStream([1]);
        var store = LocalMediaObjectStorage.CreateStore(new LocalMediaObjectStorageOptions
        {
            RootPath = directory.Path,
            PublicBaseUri = new Uri("https://cdn.example/media")
        });

        // Act
        var result = await store.Put(
            new ObjectWriteRequest("tour photos/photo 1.jpg", content, "image/jpeg", 1),
            TestContext.Current.CancellationToken);

        // Assert
        result.PublicUri.ShouldBe(new Uri("https://cdn.example/media/tour%20photos/photo%201.jpg"));
    }

    [Fact]
    public async Task Put_builds_relative_public_URI_when_base_URI_is_relative()
    {
        // Arrange
        using var directory = new TemporaryDirectory();
        await using var content = new MemoryStream([1]);
        var store = LocalMediaObjectStorage.CreateStore(new LocalMediaObjectStorageOptions
        {
            RootPath = directory.Path,
            PublicBaseUri = new Uri("/media", UriKind.Relative)
        });

        // Act
        var result = await store.Put(
            new ObjectWriteRequest("images/photo.jpg", content, "image/jpeg", 1),
            TestContext.Current.CancellationToken);

        // Assert
        result.PublicUri.ShouldBe(new Uri("/media/images/photo.jpg", UriKind.Relative));
    }
}
