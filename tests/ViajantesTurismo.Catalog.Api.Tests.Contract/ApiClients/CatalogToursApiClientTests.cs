using System.Net;
using CatalogToursApiClientTestsHelpers = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class CatalogToursApiClientTests
{
    [Fact]
    public async Task GetTourPage_requests_the_selected_management_page_and_sort()
    {
        // Arrange
        using var api = RecordedApi.Replying("""
                {"total":11,"items":[
                  {
                    "id":"11111111-1111-1111-1111-111111111111",
                    "identifier":"TOUR-1",
                    "title":"First tour",
                    "slug":"first-tour",
                    "isPublished":false,
                    "updatedAt":"2026-06-25T10:00:00+00:00"
                  }
                ]}
                """);
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetTourPage(2, CatalogTourListSort.Slug, descending: true, TestContext.Current.CancellationToken);

        // Assert
        api.Path.ShouldBe("/api/v1/catalog/tours/page?page=2&sort=Slug&descending=True");
        var page = outcome.Value.ShouldNotBeNull();
        page.Total.ShouldBe(11);
        page.Items.ShouldHaveSingleItem().Slug.ShouldBe("first-tour");
    }

    [Fact]
    public async Task UpdatePresentation_sends_management_catalog_presentation_request()
    {
        // Arrange
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var api = RecordedApi.Replying(CatalogTourJson.Tour("Updated tour", "updated-tour", isPublished: true, version: 2));
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.UpdatePresentation(
            tourId,
            new UpsertCatalogTourPresentationRequest
            {
                Title = "Updated tour",
                Slug = "updated-tour",
                Summary = "Updated summary",
                Description = "Updated description",
                Itinerary = "Updated itinerary",
                SeoTitle = "Updated SEO title",
                SeoDescription = "Updated SEO description",
                ExpectedVersion = 4
            },
            TestContext.Current.CancellationToken);

        // Assert
        var updated = outcome.Value.ShouldNotBeNull();
        api.Request.ShouldBe("PUT /api/v1/catalog/tours/11111111-1111-1111-1111-111111111111/presentation");
        api.Body.ShouldContain("\"summary\":\"Updated summary\"", StringComparison.Ordinal);
        api.Body.ShouldContain("\"expectedVersion\":4", StringComparison.Ordinal);
        api.Body.ShouldNotContain("\"isPublished\"", StringComparison.Ordinal);
        updated.IsPublished.ShouldBeTrue();
    }

    [Fact]
    public async Task Presentation_requests_target_the_tour_and_presentation_resources()
    {
        // Arrange
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var api = RecordedApi.Replying(HttpStatusCode.NotFound);
        var sut = new CatalogToursApiClient(api.Client);
        var ct = TestContext.Current.CancellationToken;
        var update = CatalogTourRequests.Presentation("Draft tour", "draft-tour");

        // Act
        await sut.GetTour(tourId, ct);
        await sut.UpdatePresentation(tourId, update, ct);

        // Assert
        api.Requests.ShouldBe(
        [
            "GET /api/v1/catalog/tours/11111111-1111-1111-1111-111111111111",
            "PUT /api/v1/catalog/tours/11111111-1111-1111-1111-111111111111/presentation"
        ]);
    }

    [Fact]
    public async Task UpdatePresentation_surfaces_a_pending_projection_as_accepted()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            new HttpResponseMessage(HttpStatusCode.Accepted));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.UpdatePresentation(
            Guid.CreateVersion7(),
            new UpsertCatalogTourPresentationRequest
            {
                Title = "Accepted tour",
                Slug = "accepted-tour",
                Summary = "Accepted summary",
                ExpectedVersion = 1
            },
            TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.UnexpectedStatus);
        outcome.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Publish_sends_explicit_publication_request()
    {
        // Arrange
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var api = RecordedApi.Replying(HttpStatusCode.NoContent);
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.Publish(
            tourId,
            new CatalogTourPublicationRequest { ExpectedVersion = 5 },
            TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("POST /api/v1/catalog/tours/11111111-1111-1111-1111-111111111111/publish");
        api.Body.ShouldContain("\"expectedVersion\":5", StringComparison.Ordinal);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Fact]
    public async Task Unpublish_sends_explicit_publication_request()
    {
        // Arrange
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var api = RecordedApi.Replying(HttpStatusCode.NoContent);
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.Unpublish(
            tourId,
            new CatalogTourPublicationRequest { ExpectedVersion = 6 },
            TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("POST /api/v1/catalog/tours/11111111-1111-1111-1111-111111111111/unpublish");
        api.Body.ShouldContain("\"expectedVersion\":6", StringComparison.Ordinal);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Publication_surfaces_a_pending_projection_as_accepted(bool publish)
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            new HttpResponseMessage(HttpStatusCode.Accepted));
        var sut = new CatalogToursApiClient(httpClient);
        var request = new CatalogTourPublicationRequest { ExpectedVersion = 3 };

        // Act
        var outcome = publish
            ? await sut.Publish(Guid.CreateVersion7(), request, TestContext.Current.CancellationToken)
            : await sut.Unpublish(Guid.CreateVersion7(), request, TestContext.Current.CancellationToken);

        // Assert
        outcome.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task GetTour_requests_management_catalog_details_endpoint()
    {
        // Arrange
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var api = RecordedApi.Replying(CatalogTourJson.Tour("Catalog tour", "catalog-tour"));
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetTour(tourId, TestContext.Current.CancellationToken);

        // Assert
        var tour = outcome.Value.ShouldNotBeNull();
        api.Path.ShouldBe("/api/v1/catalog/tours/11111111-1111-1111-1111-111111111111");
        tour.Slug.ShouldBe("catalog-tour");
    }

    [Fact]
    public async Task GetTour_rejects_a_management_payload_with_a_missing_version()
    {
        // Arrange
        using var api = RecordedApi.Replying(CatalogTourJson.Tour("Missing version", "missing-version", version: null));
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetTour(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
    }

    [Fact]
    public async Task GetTour_rejects_a_management_payload_with_a_zero_version()
    {
        // Arrange
        using var api = RecordedApi.Replying(CatalogTourJson.Tour("Zero version", "zero-version", version: 0));
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetTour(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
    }

    [Fact]
    public async Task GetTour_returns_null_when_catalog_returns_notfound()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.GetTour(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.NotFound);
    }

    [Fact]
    public async Task GetTour_returns_malformed_outcome_when_catalog_returns_success_with_null_body()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => CatalogToursApiClientTestsHelpers.JsonResponse("null"));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.GetTour(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.MalformedBody);
    }

    [Fact]
    public async Task UpdatePresentation_returns_null_when_catalog_returns_notfound()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.UpdatePresentation(
            Guid.CreateVersion7(),
            CatalogTourRequests.Presentation("Missing", "missing"),
            TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.NotFound);
    }

    [Fact]
    public async Task UpdatePresentation_returns_malformed_outcome_when_catalog_returns_success_with_null_body()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => CatalogToursApiClientTestsHelpers.JsonResponse("null"));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.UpdatePresentation(
            Guid.CreateVersion7(),
            CatalogTourRequests.Presentation("Missing", "missing"),
            TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
    }

    [Fact]
    public async Task GetTourImages_reads_management_media_without_storage_keys()
    {
        // Arrange
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var api = RecordedApi.Replying("""
                [
                  {
                    "id":"33333333-3333-3333-3333-333333333333",
                    "responsiveVariants":[
                      {
                        "width":640,
                        "height":427,
                        "contentType":"image/jpeg",
                        "fileSizeBytes":640
                      }
                    ],
                    "altText":"Cyclist on a mountain pass",
                    "isDecorative":false,
                    "requiresHumanReview":true,
                    "isAiGenerated":true
                  }
                ]
                """);
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetTourImages(tourId, TestContext.Current.CancellationToken);

        // Assert
        api.Path.ShouldBe("/api/v1/catalog/tours/11111111-1111-1111-1111-111111111111/images");
        var images = outcome.Value.ShouldNotBeNull();
        var image = images.ShouldHaveSingleItem();
        image.Id.ShouldBe(Guid.Parse("33333333-3333-3333-3333-333333333333"));
        image.ResponsiveVariants.ShouldHaveSingleItem().Width.ShouldBe(640);
    }

    [Fact]
    public async Task GetTourImages_returns_malformed_body_when_the_payload_contains_a_null_image()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            CatalogToursApiClientTestsHelpers.JsonResponse("[null]"));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.GetTourImages(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.MalformedBody);
    }

    [Fact]
    public async Task GetMediaPreview_streams_the_catalog_preview_response()
    {
        // Arrange
        var imageId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        using var api = RecordedApi.Replying(() =>
        {
            var responseContent = new ByteArrayContent("preview"u8.ToArray());
            responseContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = responseContent };
        });
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        await using var preview = await sut.GetMediaPreview(imageId, 640, "jpg", TestContext.Current.CancellationToken);
        using var buffer = new MemoryStream();
        await preview.ShouldNotBeNull().Content.CopyToAsync(buffer, TestContext.Current.CancellationToken);
        var content = buffer.ToArray();

        // Assert
        api.Path.ShouldBe("/api/v1/catalog/media/images/33333333-3333-3333-3333-333333333333/preview/640/jpg");
        content.ShouldBe("preview"u8.ToArray());
    }

    [Fact]
    public async Task UploadTourImage_sends_multipart_metadata_and_reads_created_image()
    {
        // Arrange
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var imageId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        using var content = new MemoryStream("image"u8.ToArray());
        using var api = RecordedApi.Replying(CatalogTourJson.Image(), HttpStatusCode.Created);
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.UploadTourImage(
            tourId,
            new CatalogTourImageUploadRequest(imageId, content, content.Length, "mountain.jpg", "image/jpeg", "Cyclist on a mountain pass", "Mountain pass"),
            null,
            TestContext.Current.CancellationToken);

        // Assert
        var image = outcome.Value.ShouldNotBeNull();
        image.Id.ShouldBe(imageId);
        api.Request.ShouldBe("POST /api/v1/catalog/tours/11111111-1111-1111-1111-111111111111/images");
        api.MediaType.ShouldBe("multipart/form-data");
        api.Body.ShouldContain("name=imageId", StringComparison.Ordinal);
        api.Body.ShouldContain(imageId.ToString(), StringComparison.Ordinal);
        api.Body.ShouldContain("name=file", StringComparison.Ordinal);
        api.Body.ShouldContain("filename=mountain.jpg", StringComparison.Ordinal);
        api.Body.ShouldContain("name=altText", StringComparison.Ordinal);
        api.Body.ShouldContain("Cyclist on a mountain pass", StringComparison.Ordinal);
        api.Body.ShouldContain("name=caption", StringComparison.Ordinal);
        api.Body.ShouldContain("Mountain pass", StringComparison.Ordinal);
    }

    [Fact]
    public async Task UploadTourImage_returns_null_when_tour_is_not_found()
    {
        // Arrange
        using var content = new MemoryStream("image"u8.ToArray());
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.UploadTourImage(
            Guid.CreateVersion7(),
            new CatalogTourImageUploadRequest(Guid.CreateVersion7(), content, content.Length, "missing.jpg", "image/jpeg", "Missing tour"),
            null,
            TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.NotFound);
    }

    [Fact]
    public async Task UploadTourImage_preserves_local_content_read_failures()
    {
        // Arrange
        using var content = CatalogTourImageUploads.UnreadableContent();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(
            request => RequestContentReader.ReadContentAndRespondCreated(request, TestContext.Current.CancellationToken));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        Func<Task> action = async () => await sut.UploadTourImage(
                Guid.CreateVersion7(),
                CatalogTourImageUploads.Unreadable(content),
                null,
                TestContext.Current.CancellationToken)
            .ConfigureAwait(false);

        // Assert
        await action.ShouldPreserveReadFailure(content);
        content.ReadCount.ShouldBe(1);
    }

    [Fact]
    public async Task UploadTourImage_returns_transport_failure_for_genuine_transport_errors()
    {
        // Arrange
        var requestCount = 0;
        using var content = new MemoryStream("image"u8.ToArray());
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
        {
            requestCount++;
            throw new HttpRequestException(
                HttpRequestError.ConnectionError,
                "The server connection failed.",
                new IOException("The socket closed."));
        });
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.UploadTourImage(
            Guid.CreateVersion7(),
            new CatalogTourImageUploadRequest(Guid.CreateVersion7(), content, "image.jpg", "image/jpeg", "Tour image"),
            null,
            TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.TransportFailure);
        outcome.StatusCode.ShouldBeNull();
        outcome.Message.ShouldBe("HTTP transport failed.");
        requestCount.ShouldBe(1);
        content.CanRead.ShouldBeFalse();
    }

    [Fact]
    public async Task UploadTourImage_reports_only_file_bytes_written_to_the_transport()
    {
        // Arrange
        var fileContent = new byte[100];
        var reportedBytes = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var content = new MemoryStream(fileContent, writable: false);
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (request, ct) =>
        {
            await request.Content.ShouldNotBeNull().CopyToAsync(Stream.Null, ct);
            return CatalogToursApiClientTestsHelpers.JsonResponse(CatalogTourJson.Image());
        });
        var sut = new CatalogToursApiClient(httpClient);
        var progress = new Progress<long>(bytes => reportedBytes.TrySetResult(bytes));

        // Act
        _ = await sut.UploadTourImage(
            Guid.CreateVersion7(),
            new CatalogTourImageUploadRequest(Guid.CreateVersion7(), content, fileContent.LongLength, "mountain.jpg", "image/jpeg", "Cyclist on a mountain pass"),
            progress,
            TestContext.Current.CancellationToken);
        var transferredBytes = await reportedBytes.Task.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        transferredBytes.ShouldBe(fileContent.LongLength);
    }

    [Fact]
    public async Task UploadTourImage_propagates_cancellation_to_the_HTTP_request()
    {
        // Arrange
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var content = new MemoryStream([1, 2, 3], writable: false);
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (_, ct) =>
        {
            requestStarted.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var sut = new CatalogToursApiClient(httpClient);
        using var requestCancellation = new CancellationTokenSource();

        // Act
        var upload = sut.UploadTourImage(
            Guid.CreateVersion7(),
            new CatalogTourImageUploadRequest(Guid.CreateVersion7(), content, content.Length, "mountain.jpg", "image/jpeg", "Cyclist on a mountain pass"),
            null,
            requestCancellation.Token);
        await requestStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        await requestCancellation.CancelAsync();
        Func<Task> action = async () => await upload;

        // Assert
        _ = await action.ShouldThrow<OperationCanceledException>();
    }

    [Fact]
    public async Task ReviewMediaImageAccessibility_sends_review_request_and_reads_updated_image()
    {
        // Arrange
        var imageId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        using var api = RecordedApi.Replying(CatalogTourJson.Image(requiresHumanReview: false, isAiGenerated: true));
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.ReviewMediaImageAccessibility(
            imageId,
            new PublicMediaImageAccessibilityReviewRequest
            {
                Language = PublicContentLanguageTags.EnglishUnitedStates,
                AltText = "Cyclist on a mountain pass",
                IsDecorative = false
            },
            "\"3\"",
            TestContext.Current.CancellationToken);

        // Assert
        var image = outcome.Value.ShouldNotBeNull();
        image.RequiresHumanReview.ShouldBeFalse();
        api.Request.ShouldBe("PUT /api/v1/catalog/media/images/33333333-3333-3333-3333-333333333333/accessibility-review");
        api.IfMatch.ShouldBe("\"3\"");
        api.Body.ShouldContain("Cyclist on a mountain pass", StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReviewMediaImageAccessibility_returns_null_when_image_is_not_found()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.ReviewMediaImageAccessibility(
            Guid.CreateVersion7(),
            new PublicMediaImageAccessibilityReviewRequest
            {
                Language = PublicContentLanguageTags.EnglishUnitedStates,
                AltText = "Missing image",
                IsDecorative = false
            },
            "\"3\"",
            TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.NotFound);
    }

    [Fact]
    public async Task GetMediaPreview_returns_null_and_disposes_the_not_found_response()
    {
        // Arrange
        var content = new TrackingHttpContent();
        using var response = new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = content
        };
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => response);
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var preview = await sut.GetMediaPreview(Guid.CreateVersion7(), 640, "jpg", TestContext.Current.CancellationToken);

        // Assert
        preview.ShouldBeNull();
        content.IsDisposed.ShouldBeTrue();
    }

    [Fact]
    public async Task GenerateMediaImageAccessibilityDraft_posts_the_draft_request_and_reads_the_drafted_image()
    {
        // Arrange
        var imageId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        using var api = RecordedApi.Replying(CatalogTourJson.Image("Ciclista em uma estrada de serra", isAiGenerated: true));
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.GenerateMediaImageAccessibilityDraft(
            imageId,
            new PublicMediaImageAccessibilityDraftRequest { Language = "pt-BR", Context = "Mountain stage" },
            "\"3\"",
            TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("POST /api/v1/catalog/media/images/33333333-3333-3333-3333-333333333333/accessibility-draft");
        api.IfMatch.ShouldBe("\"3\"");
        api.Body.ShouldContain("\"language\":\"pt-BR\"", StringComparison.Ordinal);
        api.Body.ShouldContain("\"context\":\"Mountain stage\"", StringComparison.Ordinal);
        var image = outcome.ShouldSucceed();
        image.Id.ShouldBe(imageId);
        image.AltText.ShouldBe("Ciclista em uma estrada de serra");
        image.IsAiGenerated.ShouldBeTrue();
        image.RequiresHumanReview.ShouldBeTrue();
    }

    [Fact]
    public async Task GenerateMediaImageAccessibilityDraft_returns_not_found_when_the_image_is_missing()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.GenerateMediaImageAccessibilityDraft(
            Guid.CreateVersion7(),
            new PublicMediaImageAccessibilityDraftRequest(),
            "\"3\"",
            TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.NotFound);
    }

    [Fact]
    public async Task GetMediaImage_reads_one_image_with_its_entity_tag()
    {
        // Arrange
        var imageId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        using var api = RecordedApi.Replying(() =>
        {
            var response = CatalogToursApiClientTestsHelpers.JsonResponse("""
                {"id":"33333333-3333-3333-3333-333333333333","responsiveVariants":[],"altText":"Cyclist on a mountain pass"}
                """);
            response.Headers.TryAddWithoutValidation("ETag", "\"3\"").ShouldBeTrue();
            return response;
        });
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetMediaImage(imageId, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("GET /api/v1/catalog/media/images/33333333-3333-3333-3333-333333333333");
        outcome.Value.ShouldNotBeNull().AltText.ShouldBe("Cyclist on a mountain pass");
        outcome.ETag.ShouldBe("\"3\"");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetNextPendingReviewImage_reads_the_next_image_or_an_empty_review_queue(bool hasPendingImage)
    {
        // Arrange
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var body = hasPendingImage
            ? $$"""{"image":{{CatalogTourJson.Image(isAiGenerated: true)}}}"""
            : """{"image":null}""";
        using var api = RecordedApi.Replying(body);
        var sut = new CatalogToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetNextPendingReviewImage(tourId, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("GET /api/v1/catalog/tours/11111111-1111-1111-1111-111111111111/images/review/next");
        var pendingImageId = outcome.ShouldSucceed().Image?.Id;
        pendingImageId.ShouldBe(hasPendingImage ? Guid.Parse("33333333-3333-3333-3333-333333333333") : null);
    }

    [Fact]
    public async Task GetTourImages_preserves_a_not_found_outcome_without_images()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.GetTourImages(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldFail(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UploadTourImage_resends_a_seekable_upload_of_undeclared_length_from_its_start()
    {
        // Arrange
        long? declaredLength = null;
        var bodies = new List<string>();
        using var content = CatalogTourImageUploads.SeekableContent();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (request, ct) =>
        {
            var multipart = request.Content.ShouldNotBeNull();
            declaredLength = multipart.Headers.ContentLength;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                using var buffer = new MemoryStream();
                await multipart.CopyToAsync(buffer, ct);
                bodies.Add(System.Text.Encoding.UTF8.GetString(buffer.ToArray()));
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = CatalogTourImageUploads.OfUndeclaredLength(content);

        // Act
        var outcome = await sut.UploadTourImage(Guid.CreateVersion7(), upload, null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        bodies.Count.ShouldBe(2);
        bodies[0].ShouldContain(CatalogTourImageUploads.SeekableContentText, StringComparison.Ordinal);
        bodies[1].ShouldBe(bodies[0]);
        declaredLength.ShouldBe(System.Text.Encoding.UTF8.GetByteCount(bodies[0]));
    }

    [Fact]
    public async Task UploadTourImage_sends_the_file_when_the_transport_serializes_synchronously()
    {
        // Arrange
        var requestBody = string.Empty;
        using var content = CatalogTourImageUploads.SeekableContent();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            using var buffer = new MemoryStream();
            request.Content.ShouldNotBeNull().CopyTo(buffer, null, TestContext.Current.CancellationToken);
            requestBody = System.Text.Encoding.UTF8.GetString(buffer.ToArray());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = CatalogTourImageUploads.OfUndeclaredLength(content);

        // Act
        var outcome = await sut.UploadTourImage(Guid.CreateVersion7(), upload, null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        requestBody.ShouldCarryTheMountainFile();
    }

    [Fact]
    public async Task UploadTourImage_preserves_local_content_read_failures_from_synchronous_serialization()
    {
        // Arrange
        using var content = CatalogTourImageUploads.UnreadableContent();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            request.Content.ShouldNotBeNull().CopyTo(Stream.Null, null, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created);
        });
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        Func<Task> action = async () => await sut.UploadTourImage(
            Guid.CreateVersion7(),
            CatalogTourImageUploads.Unreadable(content),
            null,
            TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldPreserveReadFailure(content);
    }
}
