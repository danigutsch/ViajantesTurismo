using SharedKernel.AI;
using SharedKernel.Testing.AI;
using System.Net;
using System.Text.Json;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies the accepted, conflicting and interrupted outcomes of the media delivery, upload and review routes.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class CatalogMediaWorkflowEndpointTests
{
    [Fact]
    public async Task Public_media_streams_the_rendition_of_a_published_tour_photo_without_sniffing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/public/catalog/media/{image.Id}/640/jpg", UriKind.Relative), ct);
        var body = await response.Content.ReadAsByteArrayAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("image/jpeg");
        response.Headers.GetValues("X-Content-Type-Options").ShouldHaveSingleItem().ShouldBe("nosniff");
        body.ShouldBe("rendition"u8.ToArray());
    }

    [Theory]
    [InlineData("0/jpg")]
    [InlineData("640/gif")]
    [InlineData("320/jpg")]
    public async Task Public_media_is_not_found_for_a_rendition_the_photo_does_not_have(string rendition)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/public/catalog/media/{image.Id}/{rendition}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task Public_media_hides_the_photo_of_a_tour_that_is_not_published()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/public/catalog/media/{image.Id}/640/jpg", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Public_media_is_not_found_when_the_rendition_object_is_missing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        var image = await scenario.AddReadyImage(ct);
        await scenario.Objects.Delete(CatalogTourEndpointScenario.RenditionObjectKey, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/public/catalog/media/{image.Id}/640/jpg", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Tour_images_list_the_photos_linked_to_the_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(scenario.TourPath("/images"), ct);
        var images = await response.Content.ReadFromJsonAsync<CatalogMediaImageDto[]>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        images.ShouldNotBeNull().ShouldHaveSingleItem().Id.ShouldBe(image.Id);
    }

    [Fact]
    public async Task Upload_of_a_valid_image_creates_the_tour_photo_as_its_cover()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        using var upload = MediaEndpointTestData.CreatePngUpload(CatalogTestImages.CreatePng(64, 48));

        // Act
        using var response = await client.PostAsync(scenario.TourPath("/images"), upload, ct);
        var created = await response.Content.ReadFromJsonAsync<CatalogMediaImageDto>(ct);
        var tourImages = await scenario.Images.ListByTour(scenario.TourId, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var stored = tourImages.ShouldHaveSingleItem();
        stored.Id.ShouldBe(created.ShouldNotBeNull().Id);
        stored.AltText.ShouldBe("Riders on a mountain pass");
        stored.IsCoverForTour(scenario.TourId).ShouldBeTrue();
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/catalog/media/images/{stored.Id}");
    }

    [Fact]
    public async Task Upload_is_a_conflict_when_the_gallery_changed_while_the_image_was_processed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        scenario.Images.UpsertException = new MediaGalleryPlacementConflictException();
        using var client = scenario.CreateClient();
        using var upload = MediaEndpointTestData.CreatePngUpload(CatalogTestImages.CreatePng(64, 48));

        // Act
        using var response = await client.PostAsync(scenario.TourPath("/images"), upload, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty("detail").GetString()
            .ShouldBe("The tour or its gallery changed during this upload, and nothing was saved. Retry the upload.");
        problem.GetProperty("code").GetString().ShouldBe("concurrency_conflict");
        scenario.Images.CountByTour(scenario.TourId, ct).ShouldBe(0);
    }

    [Theory]
    [InlineData(-91, 10, "Latitude", "Latitude must be between -90 and 90.")]
    [InlineData(10, 181, "Longitude", "Longitude must be between -180 and 180.")]
    [InlineData(10, null, "Latitude", "Latitude and longitude must be supplied together.")]
    [InlineData(null, 10, "Latitude", "Latitude and longitude must be supplied together.")]
    public async Task Accessibility_draft_with_coordinates_off_the_globe_or_incomplete_is_a_validation_problem(
        int? latitude, int? longitude, string field, string message)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();
        var request = new PublicMediaImageAccessibilityDraftRequest
        {
            Latitude = latitude,
            Longitude = longitude
        };

        // Act
        using var response = await client.PostIfMatch(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-draft", UriKind.Relative), request, ConditionalRequests.FirstVersion, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty(field)[0].GetString().ShouldBe(message);
    }

    [Fact]
    public async Task Accessibility_draft_reports_an_unreadable_source_object_as_unavailable()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        scenario.Objects.Seed(image.SourceObjectKey, [1], "image/jpeg", "sha256:ride");
        scenario.Objects.FailNext(ObjectStoreOperation.OpenRead, new IOException("disk"), image.SourceObjectKey);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostIfMatch(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-draft", UriKind.Relative),
            new PublicMediaImageAccessibilityDraftRequest(),
            ConditionalRequests.FirstVersion,
            ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        problem.GetProperty("detail").GetString().ShouldBe("Media image source object is unavailable.");
    }

    [Theory]
    [InlineData("accessibility-draft")]
    [InlineData("accessibility-review")]
    public async Task An_accessibility_edit_is_a_conflict_when_the_tour_of_the_photo_changed_before_the_save(string operation)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        scenario.Objects.Seed(image.SourceObjectKey, CatalogTestImages.CreatePng(64, 48), "image/png", "sha256:ride");
        scenario.Images.UpsertException = new MediaGalleryPlacementConflictException();
        scenario.Replace<IImageTextGenerator>(new TestImageTextGenerator(new ImageTextGenerationResult("Riders", null)));
        using var client = scenario.CreateClient();
        var path = new Uri($"/api/v1/catalog/media/images/{image.Id}/{operation}", UriKind.Relative);

        // Act
        using var response = operation == "accessibility-draft"
            ? await client.PostIfMatch(path, new PublicMediaImageAccessibilityDraftRequest(), ConditionalRequests.FirstVersion, ct)
            : await client.PutIfMatch(path, new PublicMediaImageAccessibilityReviewRequest { AltText = "Riders at dawn" }, ConditionalRequests.FirstVersion, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty("detail").GetString()
            .ShouldBe("The tour of this photo changed at the same moment, and nothing was saved. Send the same request again.");
        problem.GetProperty("code").GetString().ShouldBe("concurrency_conflict");
    }

    [Fact]
    public async Task Review_that_rewrites_the_existing_text_saves_the_edit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutIfMatch(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-review", UriKind.Relative),
            new PublicMediaImageAccessibilityReviewRequest { AltText = "Riders at dawn", Caption = "Dawn" },
            ConditionalRequests.FirstVersion,
            ct);
        var reviewed = await response.Content.ReadFromJsonAsync<CatalogMediaImageDto>(ct);
        var saved = await scenario.Images.GetImage(image.Id, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = reviewed.ShouldNotBeNull().AccessibilityTexts.ShouldHaveSingleItem();
        text.AltText.ShouldBe("Riders at dawn");
        text.Caption.ShouldBe("Dawn");
        saved.ShouldNotBeNull().AltText.ShouldBe("Riders at dawn");
    }

    [Fact]
    public async Task Review_in_a_language_without_text_adds_that_language()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutIfMatch(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-review", UriKind.Relative),
            new PublicMediaImageAccessibilityReviewRequest
            {
                Language = PublicContentLanguageTags.PortugueseBrazil,
                AltText = "Ciclistas em um passo de montanha"
            },
            ConditionalRequests.FirstVersion,
            ct);
        var reviewed = await response.Content.ReadFromJsonAsync<CatalogMediaImageDto>(ct);
        var saved = await scenario.Images.GetImage(image.Id, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        reviewed.ShouldNotBeNull().AccessibilityTexts.Select(text => text.Language).Order(StringComparer.Ordinal).ToArray().ShouldBe(
            [PublicContentLanguageTags.EnglishUnitedStates, PublicContentLanguageTags.PortugueseBrazil]);
        saved.ShouldNotBeNull().AltText.ShouldBe("Riders on a mountain pass");
    }

    [Fact]
    public async Task Review_that_cannot_be_saved_is_a_server_error_and_does_not_report_the_reviewed_text()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        scenario.Images.UpsertException = new IOException("The media database is unreachable.");
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutIfMatch(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-review", UriKind.Relative),
            new PublicMediaImageAccessibilityReviewRequest { AltText = "Riders at dawn" },
            ConditionalRequests.FirstVersion,
            ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        body.ShouldNotContain("Riders at dawn", StringComparison.Ordinal);
        body.ShouldNotContain("unreachable", StringComparison.Ordinal);
    }
}
