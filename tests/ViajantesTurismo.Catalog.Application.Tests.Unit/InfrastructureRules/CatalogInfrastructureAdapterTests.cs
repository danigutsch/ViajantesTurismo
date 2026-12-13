using Microsoft.Extensions.Options;
using ViajantesTurismo.Catalog.Infrastructure.Media;
using ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.InfrastructureRules;

/// <summary>Verifies the Catalog adapters that need no database: local media storage, its options, the AI client and the transport context.</summary>
public sealed class CatalogInfrastructureAdapterTests
{
    [Fact]
    public void Local_media_public_address_joins_the_configured_base_and_the_object_key()
    {
        // Arrange
        using var directory = TemporaryMediaDirectory.Create();
        var store = new LocalMediaObjectStore(Options.Create(new LocalMediaObjectStorageOptions
        {
            RootPath = directory.Path,
            PublicBaseUri = new Uri("https://cdn.example/media")
        }));

        // Act
        var address = store.GetPublicUri("images/tour photo.jpg");

        // Assert
        address.AbsoluteUri.ShouldBe("https://cdn.example/media/images/tour%20photo.jpg");
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("/rooted")]
    public async Task Local_media_listing_refuses_a_prefix_that_leaves_the_media_root(string prefix)
    {
        // Arrange
        using var directory = TemporaryMediaDirectory.Create();
        var store = new LocalMediaObjectStore(Options.Create(new LocalMediaObjectStorageOptions { RootPath = directory.Path }));

        // Act
        Func<Task> list = async () => _ = await store.ListKeys(prefix, TestContext.Current.CancellationToken);

        // Assert
        var exception = await list.ShouldThrow<ArgumentException>();
        exception.ParamName.ShouldBe("prefix");
    }

    [Theory]
    [InlineData("photo.avif", "image/avif")]
    [InlineData("photo.gif", "image/gif")]
    [InlineData("favicon.ico", "image/x-icon")]
    [InlineData("photo.JPEG", "image/jpeg")]
    [InlineData("photo.png", "image/png")]
    [InlineData("photo.webp", "image/webp")]
    [InlineData("notes.txt", "application/octet-stream")]
    public async Task Local_media_content_type_follows_the_object_extension(string fileName, string expectedContentType)
    {
        // Arrange
        using var directory = TemporaryMediaDirectory.Create();
        await File.WriteAllBytesAsync(Path.Combine(directory.Path, fileName), [1, 2], TestContext.Current.CancellationToken);
        var store = new LocalMediaObjectStore(Options.Create(new LocalMediaObjectStorageOptions { RootPath = directory.Path }));

        // Act
        using var result = await store.OpenRead(fileName, TestContext.Current.CancellationToken);

        // Assert
        result.ContentType.ShouldBe(expectedContentType);
    }

    [Fact]
    public void Local_media_options_are_invalid_when_the_public_base_URI_is_empty()
    {
        // Arrange
        var options = new LocalMediaObjectStorageOptions { PublicBaseUri = new Uri(string.Empty, UriKind.Relative) };

        // Act
        var result = new LocalMediaObjectStorageOptionsValidator().Validate(null, options);

        // Assert
        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldBe("Local media storage public base URI must be provided.");
    }

    [Theory]
    [InlineData("http://localhost:4000/", "http://localhost:4000/")]
    [InlineData(null, null)]
    public void AI_generator_client_targets_the_configured_provider_endpoint(string? endpoint, string? expectedBaseAddress)
    {
        // Act
        var baseAddress = CatalogAiHttpClientTestServices.ResolveGeneratorBaseAddress(endpoint);

        // Assert
        baseAddress.ShouldBe(expectedBaseAddress is null ? null : new Uri(expectedBaseAddress));
    }

    [Fact]
    public void Transport_context_applies_the_contributed_conventions_and_model()
    {
        // Arrange
        var configuration = new RecordingTransportDbContextConfiguration();
        using var dbContext = CatalogIntegrationTransportDbContextTestFactory.Create([configuration]);

        // Act
        var entityTypes = dbContext.Model.GetEntityTypes().Select(entityType => entityType.ClrType).ToArray();

        // Assert
        entityTypes.ShouldBe([typeof(TransportMarkerEntity)]);
        configuration.ConfiguredConventions.ShouldBeTrue();
    }

    [Fact]
    public void Transport_context_has_an_empty_model_without_contributed_configuration()
    {
        // Arrange
        using var dbContext = CatalogIntegrationTransportDbContextTestFactory.Create(null);

        // Act
        var entityTypes = dbContext.Model.GetEntityTypes().ToArray();

        // Assert
        entityTypes.ShouldBeEmpty();
    }
}
