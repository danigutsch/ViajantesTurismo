using System.Net;
using System.Text.Json;
using SharedKernel.AI;
using SharedKernel.Testing.AI;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies the rejections of the media delivery, upload and accessibility routes.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class CatalogMediaEndpointTests
{
    private const string EmptyId = "00000000-0000-0000-0000-000000000000";

    [Fact]
    public async Task Public_media_hides_the_empty_image_identifier_without_caching()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/public/catalog/media/{EmptyId}/640/jpg", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    [Theory]
    [InlineData($"/api/v1/catalog/media/images/{EmptyId}/preview/640/jpg")]
    [InlineData($"/api/v1/catalog/tours/{EmptyId}/images")]
    public async Task Management_media_reads_reject_the_empty_identifier(string path)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Tour_images_are_not_found_for_an_unknown_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/catalog/tours/{Guid.CreateVersion7()}/images", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Management_preview_streams_the_stored_rendition()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/preview/640/jpg", UriKind.Relative), ct);
        var body = await response.Content.ReadAsByteArrayAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("image/jpeg");
        body.ShouldBe("rendition"u8.ToArray());
    }

    [Theory]
    [InlineData("0/jpg")]
    [InlineData("640/gif")]
    [InlineData("320/jpg")]
    [InlineData("640/png")]
    public async Task Management_preview_is_not_found_for_a_rendition_the_image_does_not_have(string rendition)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/preview/{rendition}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Management_preview_is_not_found_when_the_rendition_object_is_missing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        await scenario.Objects.Delete(CatalogTourEndpointScenario.RenditionObjectKey, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/preview/640/jpg", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Management_preview_is_not_found_when_the_rendition_disappears_while_it_is_opened(bool directoryIsMissing)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        scenario.Objects.FailNext(
            ObjectStoreOperation.OpenRead,
            directoryIsMissing ? new DirectoryNotFoundException("gone") : new FileNotFoundException("gone"),
            CatalogTourEndpointScenario.RenditionObjectKey);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/preview/640/jpg", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Upload_of_bytes_that_do_not_match_the_declared_image_type_is_a_validation_problem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        using var upload = MediaEndpointTestData.CreatePngUpload(MediaEndpointTestData.NotAnImage);

        // Act
        using var response = await client.PostAsync(scenario.TourPath("/images"), upload, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").EnumerateObject().ShouldNotBeEmpty();
        scenario.Images.CountByTour(scenario.TourId, ct).ShouldBe(0);
    }

    [Fact]
    public async Task Upload_reports_the_scanner_as_unavailable_and_stores_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        scenario.Replace<IMediaUploadScanner>(new StubMediaUploadScanner(new MediaUploadScanResult(MediaUploadScanStatus.Failed)));
        using var client = scenario.CreateClient();
        using var upload = MediaEndpointTestData.CreatePngUpload(MediaEndpointTestData.PngSignatureOnly);

        // Act
        using var response = await client.PostAsync(scenario.TourPath("/images"), upload, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        problem.GetProperty("detail").GetString().ShouldBe("Media upload scanner is unavailable.");
        scenario.Images.CountByTour(scenario.TourId, ct).ShouldBe(0);
    }

    [Theory]
    [InlineData("/accessibility-draft", "POST")]
    [InlineData("/accessibility-review", "PUT")]
    public async Task Accessibility_changes_reject_the_empty_image_identifier(string action, string method)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        using var request = new HttpRequestMessage(
            new HttpMethod(method), new Uri($"/api/v1/catalog/media/images/{EmptyId}{action}", UriKind.Relative))
        {
            Content = JsonContent.Create(new { language = PublicContentLanguageTags.EnglishUnitedStates, altText = "Riders" })
        };

        // Act
        using var response = await client.SendAsync(request, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("xx-XX", 0, null, null, "Language", "Language must be a supported culture.")]
    [InlineData("en-US", 1001, null, null, "Context", "Context cannot exceed 1000 characters.")]
    [InlineData("en-US", 0, 91, 10, "Latitude", "Latitude must be between -90 and 90.")]
    [InlineData("en-US", 0, 10, -181, "Longitude", "Longitude must be between -180 and 180.")]
    public async Task Accessibility_draft_request_outside_the_contract_is_a_validation_problem(
        string language, int contextLength, int? latitude, int? longitude, string field, string message)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();
        var request = new PublicMediaImageAccessibilityDraftRequest
        {
            Language = language,
            Context = new string('c', contextLength),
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
    public async Task Accessibility_draft_is_not_found_when_the_image_source_object_is_missing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostIfMatch(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-draft", UriKind.Relative),
            new PublicMediaImageAccessibilityDraftRequest(),
            ConditionalRequests.FirstVersion,
            ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Accessibility_draft_that_breaks_the_text_limits_is_a_validation_problem_and_is_not_saved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        scenario.Objects.Seed(image.SourceObjectKey, [1], "image/jpeg", "sha256:ride");
        scenario.Replace<IImageTextGenerator>(new TestImageTextGenerator(new ImageTextGenerationResult(new string('a', 5_000), null)));
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostIfMatch(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-draft", UriKind.Relative),
            new PublicMediaImageAccessibilityDraftRequest(),
            ConditionalRequests.FirstVersion,
            ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        var saved = await scenario.Images.GetImage(image.Id, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").EnumerateObject().ShouldNotBeEmpty();
        saved.ShouldNotBeNull().AltText.ShouldBe("Riders on a mountain pass");
        saved.IsAiGenerated.ShouldBeFalse();
    }

    [Fact]
    public async Task Reviewing_a_generated_draft_unchanged_approves_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        scenario.Objects.Seed(image.SourceObjectKey, [1], "image/jpeg", "sha256:ride");
        scenario.Replace<IImageTextGenerator>(new TestImageTextGenerator(new ImageTextGenerationResult("Riders at dawn", "Dawn")));
        using var client = scenario.CreateClient();
        var imagePath = $"/api/v1/catalog/media/images/{image.Id}";
        using var drafted = await client.PostIfMatch(
            new Uri(imagePath + "/accessibility-draft", UriKind.Relative), new PublicMediaImageAccessibilityDraftRequest(), ConditionalRequests.FirstVersion, ct);

        // Act
        using var response = await client.PutIfMatch(
            new Uri(imagePath + "/accessibility-review", UriKind.Relative),
            new PublicMediaImageAccessibilityReviewRequest { AltText = "Riders at dawn", Caption = "Dawn" },
            drafted.Headers.ETag?.ToString(),
            ct);
        var reviewed = await response.Content.ReadFromJsonAsync<CatalogMediaImageDto>(ct);

        // Assert
        drafted.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = reviewed.ShouldNotBeNull().AccessibilityTexts.ShouldHaveSingleItem();
        text.AltText.ShouldBe("Riders at dawn");
        text.RequiresHumanReview.ShouldBeFalse();
    }

    [Theory]
    [InlineData(false, " ")]
    [InlineData(true, "Riders at dawn")]
    public async Task Review_that_contradicts_the_decorative_flag_is_a_validation_problem(bool isDecorative, string altText)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutIfMatch(
            new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-review", UriKind.Relative),
            new PublicMediaImageAccessibilityReviewRequest { AltText = altText, IsDecorative = isDecorative },
            ConditionalRequests.FirstVersion,
            ct);
        var saved = await scenario.Images.GetImage(image.Id, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        saved.ShouldNotBeNull().AltText.ShouldBe("Riders on a mountain pass");
        saved.IsDecorative.ShouldBeFalse();
    }
}
