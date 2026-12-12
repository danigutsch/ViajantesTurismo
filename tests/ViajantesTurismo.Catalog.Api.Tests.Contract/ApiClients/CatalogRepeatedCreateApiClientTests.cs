using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Catalog.Contracts.Http;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Covers how the Catalog API clients answer a create that the API already has, and any other conflict.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class CatalogRepeatedCreateApiClientTests
{
    [Fact]
    public async Task A_repeated_upload_is_a_conflict_with_the_stored_image()
    {
        // Arrange
        using var content = new MemoryStream("image"u8.ToArray());
        using var httpClient = CatalogConflictResponses.CreateClient(
            ApiProblemCodes.AlreadyCreated,
            () => ContractHttpClientTestHelper.JsonResponse(CatalogConflictResponses.TourImagesJson));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.UploadTourImage(
            Guid.CreateVersion7(),
            CatalogConflictResponses.CreateUpload(CatalogConflictResponses.StoredImageId, content),
            null,
            TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBe(new Uri($"/api/v1/catalog/media/images/{CatalogConflictResponses.StoredImageId}", UriKind.Relative));
        outcome.Value.ShouldNotBeNull().Id.ShouldBe(CatalogConflictResponses.StoredImageId);
    }

    [Fact]
    public async Task A_repeated_upload_of_an_image_that_the_tour_does_not_have_is_a_conflict()
    {
        // Arrange
        using var content = new MemoryStream("image"u8.ToArray());
        using var httpClient = CatalogConflictResponses.CreateClient(
            ApiProblemCodes.AlreadyCreated,
            () => ContractHttpClientTestHelper.JsonResponse(CatalogConflictResponses.TourImagesJson));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.UploadTourImage(
            Guid.CreateVersion7(),
            CatalogConflictResponses.CreateUpload(Guid.CreateVersion7(), content),
            null,
            TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBeNull();
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task A_repeated_upload_whose_image_cannot_be_read_reports_the_read_failure()
    {
        // Arrange
        using var content = new MemoryStream("image"u8.ToArray());
        using var httpClient = CatalogConflictResponses.CreateClient(
            ApiProblemCodes.AlreadyCreated,
            () => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.UploadTourImage(
            Guid.CreateVersion7(),
            CatalogConflictResponses.CreateUpload(CatalogConflictResponses.StoredImageId, content),
            null,
            TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        outcome.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Any_other_conflict_of_an_upload_stays_a_conflict()
    {
        // Arrange
        using var content = new MemoryStream("image"u8.ToArray());
        using var httpClient = CatalogConflictResponses.CreateClient("conflict");
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.UploadTourImage(
            Guid.CreateVersion7(),
            CatalogConflictResponses.CreateUpload(CatalogConflictResponses.StoredImageId, content),
            null,
            TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
    }

    [Fact]
    public async Task A_repeated_content_create_is_a_conflict_with_the_location_of_the_stored_entry()
    {
        // Arrange
        using var httpClient = CatalogConflictResponses.CreateClient(ApiProblemCodes.AlreadyCreated);
        var sut = new PublicContentApiClient(httpClient);

        // Act
        var outcome = await sut.SaveContent("home.hero", CatalogConflictResponses.CreateContent(), entityTag: null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBe(new Uri("/api/v1/catalog/public-content/home.hero", UriKind.Relative));
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task A_content_key_that_another_entry_uses_stays_a_conflict()
    {
        // Arrange
        using var httpClient = CatalogConflictResponses.CreateClient("conflict");
        var sut = new PublicContentApiClient(httpClient);

        // Act
        var outcome = await sut.SaveContent("home.hero", CatalogConflictResponses.CreateContent(), entityTag: null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Location.ShouldBeNull();
    }
}
