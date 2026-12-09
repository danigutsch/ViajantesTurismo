using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.ContractTests.ApiClients;

/// <summary>Verifies that clients written before the newer overloads existed keep answering through their original members.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class CatalogToursApiClientContractDefaultsTests
{
    private static readonly Guid Tour = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetTour_with_an_image_projection_falls_back_to_the_original_read(bool includeImages)
    {
        // Arrange
        var legacy = new LegacyCatalogToursApiClient();
        ICatalogToursApiClient sut = legacy;

        // Act
        var outcome = await sut.GetTour(Tour, includeImages, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        outcome.Message.ShouldBe("legacy read");
        legacy.Calls.ShouldHaveSingleItem().ShouldBe($"GetTour {Tour}");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdatePresentation_with_an_image_projection_falls_back_to_the_original_update(bool includeImages)
    {
        // Arrange
        var legacy = new LegacyCatalogToursApiClient();
        ICatalogToursApiClient sut = legacy;
        var request = new UpsertCatalogTourPresentationRequest { Title = "Draft tour", Slug = "draft-tour", ExpectedVersion = 1 };

        // Act
        var outcome = await sut.UpdatePresentation(Tour, request, includeImages, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Message.ShouldBe("legacy update");
        legacy.Calls.ShouldHaveSingleItem().ShouldBe($"UpdatePresentation {Tour} draft-tour");
    }

    [Fact]
    public async Task UploadTourImage_with_progress_falls_back_to_the_original_upload_without_reporting()
    {
        // Arrange
        var legacy = new LegacyCatalogToursApiClient();
        ICatalogToursApiClient sut = legacy;
        var reports = new List<long>();
        var progress = new RecordingProgress(reports);
        using var content = new MemoryStream([1, 2, 3], writable: false);
        var request = new CatalogTourImageUploadRequest(content, "mountain.jpg", "image/jpeg", "Cyclist on a mountain pass");

        // Act
        var outcome = await sut.UploadTourImage(Tour, request, progress, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Forbidden);
        outcome.Message.ShouldBe("legacy upload");
        legacy.Calls.ShouldHaveSingleItem().ShouldBe($"UploadTourImage {Tour} mountain.jpg");
        reports.ShouldBeEmpty();
    }
}
