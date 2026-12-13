using System.Text.Json;
using SharedKernel.AI;
using SharedKernel.HttpCaching.AspNetCore;
using SharedKernel.Testing;
using SharedKernel.Testing.AI;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Preconditions;

/// <summary>Covers the entity tag of a photo, and the <c>If-Match</c> that guards a change of its accessibility text.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class ImageReviewPreconditionEndpointTests
{
    private const string Draft = "accessibility-draft";
    private const string Review = "accessibility-review";

    [Fact]
    public async Task The_entity_tag_of_a_read_guards_the_draft_and_the_review_of_a_photo()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var images = new TestPublicMediaImageStore();
        var objects = MediaObjectStoreTestFactory.Create();
        var image = PublicMediaImageTestFactory.CreateReadyImage(Guid.CreateVersion7(), "one.jpg", "one-640.jpg", "sha256:one", "Riders");
        await images.Upsert(image, GalleryEditPermit.Unrestricted, ct);
        objects.Seed(image.SourceObjectKey, [1], "image/jpeg", "sha256:one");
        await using var factory = CatalogApiTestHost.Create(images, objects, new TestImageTextGenerator(new ImageTextGenerationResult("Riders at dawn", null)));
        using var client = factory.CreateClient();
        var path = $"/api/v1/catalog/media/images/{image.Id}";

        // Act
        using var read = await client.GetAsync(new Uri(path, UriKind.Relative), ct);
        using var drafted = await client.PostIfMatch(
            new Uri($"{path}/{Draft}", UriKind.Relative), new PublicMediaImageAccessibilityDraftRequest(), read.Headers.ETag?.ToString(), ct);
        using var reviewed = await client.PutIfMatch(
            new Uri($"{path}/{Review}", UriKind.Relative),
            new PublicMediaImageAccessibilityReviewRequest { AltText = "Riders at dawn" },
            drafted.Headers.ETag?.ToString(),
            ct);
        var photo = await read.Content.ReadFromJsonAsync<CatalogMediaImageDto>(ct);

        // Assert
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var entityTag = read.Headers.ETag.ShouldNotBeNull();
        entityTag.IsWeak.ShouldBeFalse();
        entityTag.Tag.ShouldBe("\"1\"");
        photo.ShouldNotBeNull().AltText.ShouldBe("Riders");
        drafted.StatusCode.ShouldBe(HttpStatusCode.OK);
        drafted.Headers.ETag.ShouldNotBeNull().Tag.ShouldBe("\"2\"");
        reviewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        reviewed.Headers.ETag.ShouldNotBeNull().Tag.ShouldBe("\"3\"");
    }

    [Theory]
    [InlineData(Draft, null, HttpStatusCode.PreconditionRequired, PreconditionProblems.RequiredCode)]
    [InlineData(Draft, "1", HttpStatusCode.BadRequest, PreconditionProblems.InvalidIfMatchCode)]
    [InlineData(Draft, "\"2\"", HttpStatusCode.PreconditionFailed, PreconditionProblems.FailedCode)]
    [InlineData(Review, null, HttpStatusCode.PreconditionRequired, PreconditionProblems.RequiredCode)]
    [InlineData(Review, "1", HttpStatusCode.BadRequest, PreconditionProblems.InvalidIfMatchCode)]
    [InlineData(Review, "\"2\"", HttpStatusCode.PreconditionFailed, PreconditionProblems.FailedCode)]
    [InlineData(Review, "W/\"1\"", HttpStatusCode.PreconditionFailed, PreconditionProblems.FailedCode)]
    public async Task A_change_that_does_not_name_the_stored_version_changes_nothing(
        string operation, string? ifMatch, HttpStatusCode expectedStatus, string expectedCode)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var images = new TestPublicMediaImageStore();
        var objects = MediaObjectStoreTestFactory.Create();
        var image = PublicMediaImageTestFactory.CreateReadyImage(Guid.CreateVersion7(), "one.jpg", "one-640.jpg", "sha256:one", "Riders");
        await images.Upsert(image, GalleryEditPermit.Unrestricted, ct);
        objects.Seed(image.SourceObjectKey, [1], "image/jpeg", "sha256:one");
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Riders at dawn", null));
        await using var factory = CatalogApiTestHost.Create(images, objects, generator);
        using var client = factory.CreateClient();
        var route = new Uri($"/api/v1/catalog/media/images/{image.Id}/{operation}", UriKind.Relative);

        // Act
        using var response = operation == Draft
            ? await client.PostIfMatch(route, new PublicMediaImageAccessibilityDraftRequest(), ifMatch, ct)
            : await client.PutIfMatch(route, new PublicMediaImageAccessibilityReviewRequest { AltText = "Riders at dawn" }, ifMatch, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        var stored = await images.GetImage(image.Id, ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        problem.GetProperty(ApiProblemCodes.ExtensionName).GetString().ShouldBe(expectedCode);
        stored.ShouldNotBeNull().AltText.ShouldBe("Riders");
        generator.LastRequest.ShouldBeNull();
    }

    [Fact]
    public async Task A_draft_is_not_stored_when_a_reviewer_changes_the_photo_during_the_generation()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var images = new TestPublicMediaImageStore();
        var objects = MediaObjectStoreTestFactory.Create();
        var image = PublicMediaImageTestFactory.CreateReadyImage(Guid.CreateVersion7(), "one.jpg", "one-640.jpg", "sha256:one", "Riders");
        var stored = await images.Upsert(image, GalleryEditPermit.Unrestricted, ct);
        objects.Seed(image.SourceObjectKey, [1], "image/jpeg", "sha256:one");
        var generator = new TestImageTextGenerator(new ImageTextGenerationResult("Generated", null))
        {
            BeforeResult = async _ =>
            {
                stored.SetReviewedAccessibilityText(PublicContentCultures.EnglishUnitedStates, "Riders at dawn", null, isDecorative: false).IsSuccess.ShouldBeTrue();
                await images.Upsert(stored, GalleryEditPermit.Unrestricted, ct);
            }
        };
        await using var factory = CatalogApiTestHost.Create(images, objects, generator);
        using var client = factory.CreateClient();

        // Act
        using var response = await client.PostIfMatch(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/{Draft}", UriKind.Relative),
            new PublicMediaImageAccessibilityDraftRequest(),
            ConditionalRequests.FirstVersion,
            ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        var kept = await images.GetImage(image.Id, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        problem.GetProperty(ApiProblemCodes.ExtensionName).GetString().ShouldBe(PreconditionProblems.FailedCode);
        kept.ShouldNotBeNull().AltText.ShouldBe("Riders at dawn");
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", HttpStatusCode.BadRequest)]
    [InlineData("1d02ec44-41b5-4d3a-878b-89f53261a803", HttpStatusCode.NotFound)]
    public async Task A_read_of_no_stored_photo_has_no_entity_tag(string id, HttpStatusCode expectedStatus)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = CatalogApiTestHost.Create();
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/catalog/media/images/{id}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        response.Headers.ETag.ShouldBeNull();
    }
}
