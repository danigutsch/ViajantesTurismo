using System.Text.Json;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Covers how the Catalog creates answer a missing identifier, a repeated create and any other conflict.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class CatalogRepeatedCreateEndpointTests
{
    [Fact]
    public async Task A_repeated_image_upload_is_already_created_and_stores_one_image()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await MediaUploadKestrelScenario.Start();
        var imageId = Guid.CreateVersion7();

        // Act
        using var created = await scenario.Upload(imageId.ToString(), ct);
        using var repeated = await scenario.Upload(imageId.ToString(), ct);
        var image = await created.Content.ReadFromJsonAsync<CatalogMediaImageDto>(ct);
        var problem = await repeated.Content.ReadFromJsonAsync<JsonElement>(ct);
        var storedImages = await scenario.PersistedImageCount(ct);
        var storedObjects = await scenario.StoredObjectCount(ct);

        // Assert
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        image.ShouldNotBeNull().Id.ShouldBe(imageId);
        repeated.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty(ApiProblemCodes.ExtensionName).GetString().ShouldBe(ApiProblemCodes.AlreadyCreated);
        storedImages.ShouldBe(1);
        storedObjects.ShouldBe(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-an-identifier")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task An_image_upload_without_an_identifier_is_a_bad_request_and_stores_nothing(string? imageId)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await MediaUploadKestrelScenario.Start();

        // Act
        using var response = await scenario.Upload(imageId, ct);
        var storedImages = await scenario.PersistedImageCount(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        storedImages.ShouldBe(0);
    }

    [Fact]
    public async Task Content_saved_for_a_key_that_another_entry_uses_is_a_conflict_that_is_not_a_repeat()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = CatalogApiTestHost.Create();
        using var client = factory.CreateClient();
        var route = new Uri("/api/v1/catalog/public-content/home.hero", UriKind.Relative);
        var original = CatalogApiCachingTestData.CreateContentRequest("Original");
        using var created = await client.PutAsJsonAsync(route, original, ct);

        // Act
        using var conflict = await client.PutAsJsonAsync(route, CatalogApiCachingTestData.CreateContentRequest("Other"), ct);
        var problem = await conflict.Content.ReadFromJsonAsync<JsonElement>(ct);
        var stored = await client.GetFromJsonAsync<PublicContentDto>(route, ct);

        // Assert
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty(ApiProblemCodes.ExtensionName).GetString().ShouldBe(ApiProblemCodes.ContentKeyInUse);
        stored.ShouldNotBeNull().Id.ShouldBe(original.Id);
        stored.Variants.Select(variant => variant.Title).ShouldContain("Original");
    }
}
