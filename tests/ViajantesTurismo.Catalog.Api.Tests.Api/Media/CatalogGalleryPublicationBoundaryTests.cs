using System.Net.Http.Headers;
using SharedKernel.Testing;
using SharedKernel.EventSourcing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Media;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class CatalogGalleryPublicationBoundaryTests
{
    [Theory]
    [InlineData("Operator", true, false, HttpStatusCode.Forbidden)]
    [InlineData("Operator", false, false, HttpStatusCode.Created)]
    [InlineData("Admin", true, false, HttpStatusCode.Created)]
    [InlineData("Operator", false, true, HttpStatusCode.Forbidden)]
    public async Task Uploading_live_gallery_content_requires_a_publisher(string role, bool published, bool publicationPending, HttpStatusCode expectedStatus)
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var tours = new TestCatalogTourReadModelStore();
        var tour = new CatalogTourDraftReadModel(tourId, Guid.CreateVersion7(), "TOUR-BOUNDARY", "Boundary Tour", "boundary-tour", published, 1, TimeProvider.System.GetUtcNow());
        await tours.UpsertDraft(tour, TestContext.Current.CancellationToken);
        var events = new TestEventStore();
        events.SeedTour(tour);
        if (publicationPending)
        {
            _ = await events.Append(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId), ExpectedStreamRevision.From(StreamRevision.From(1)),
                [new CatalogTourPublished(tourId)], TestContext.Current.CancellationToken);
        }
        var images = new TestPublicMediaImageStore();
        await using var factory = CatalogApiTestHost.Create(tours, images, events);
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
        using var content = new MultipartFormDataContent();
        using var file = new ByteArrayContent(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAD0lEQVR4nGNgSDsDRXAWAEMEBy263W6BAAAAAElFTkSuQmCC"));
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(file, "file", "tour.png");
        content.Add(new StringContent(Guid.CreateVersion7().ToString()), "imageId");
        content.Add(new StringContent("New gallery content"), "altText");

        // Act
        using var response = await client.PostAsync(new Uri($"/api/v1/catalog/tours/{tourId}/images", UriKind.Relative), content, TestContext.Current.CancellationToken);
        var stored = await images.ListByTour(tourId, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        stored.Count.ShouldBe(expectedStatus == HttpStatusCode.Created ? 1 : 0);
    }

    [Theory]
    [InlineData("Operator", true, false, PublicContentLanguageTags.EnglishUnitedStates, HttpStatusCode.Forbidden)]
    [InlineData("Operator", true, false, PublicContentLanguageTags.PortugueseBrazil, HttpStatusCode.Forbidden)]
    [InlineData("Operator", false, false, PublicContentLanguageTags.EnglishUnitedStates, HttpStatusCode.OK)]
    [InlineData("Admin", true, false, PublicContentLanguageTags.EnglishUnitedStates, HttpStatusCode.OK)]
    [InlineData("Operator", false, true, PublicContentLanguageTags.EnglishUnitedStates, HttpStatusCode.Forbidden)]
    public async Task Reviewing_live_gallery_content_requires_a_publisher(string role, bool published, bool publicationPending, string language, HttpStatusCode expectedStatus)
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var tours = new TestCatalogTourReadModelStore();
        var tour = new CatalogTourDraftReadModel(tourId, Guid.CreateVersion7(), "TOUR-BOUNDARY", "Boundary Tour", "boundary-tour", published, 1, TimeProvider.System.GetUtcNow());
        await tours.UpsertDraft(tour, TestContext.Current.CancellationToken);
        var events = new TestEventStore();
        events.SeedTour(tour);
        if (publicationPending)
        {
            _ = await events.Append(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId), ExpectedStreamRevision.From(StreamRevision.From(1)),
                [new CatalogTourPublished(tourId)], TestContext.Current.CancellationToken);
        }
        var image = PublicMediaImageTestFactory.CreateReadyImage(tourId, "source.jpg", "public.jpg", "sha256:boundary", "Existing text", 0, true);
        var images = new TestPublicMediaImageStore();
        await images.Upsert(image, GalleryEditPermit.Unrestricted, TestContext.Current.CancellationToken);
        await using var factory = CatalogApiTestHost.Create(tours, images, events);
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);

        // Act
        using var response = await client.PutIfMatch(new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-review", UriKind.Relative),
            new PublicMediaImageAccessibilityReviewRequest { Language = language, AltText = "Replacement public text", Caption = "Replacement caption" }, ConditionalRequests.FirstVersion, TestContext.Current.CancellationToken);
        var saved = await images.GetImage(image.Id, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        saved.ShouldNotBeNull();
        if (expectedStatus == HttpStatusCode.Forbidden)
        {
            saved.AltText.ShouldBe("Existing text");
            saved.Caption.ShouldBeNull();
            saved.AccessibilityTexts.Count.ShouldBe(1);
        }
    }
    [Theory]
    [InlineData(PublicContentLanguageTags.EnglishUnitedStates)]
    [InlineData(PublicContentLanguageTags.PortugueseBrazil)]
    public async Task Generating_a_draft_cannot_replace_live_metadata_without_a_publisher(string language)
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var tours = new TestCatalogTourReadModelStore();
        await tours.UpsertDraft(new CatalogTourDraftReadModel(tourId, Guid.CreateVersion7(), "TOUR-DRAFT", "Draft Tour", "draft-tour", true, 1, TimeProvider.System.GetUtcNow()), TestContext.Current.CancellationToken);
        var image = PublicMediaImageTestFactory.CreateReadyImage(tourId, "source.jpg", "public.jpg", "sha256:draft", "Existing text", 0, true);
        var images = new TestPublicMediaImageStore();
        await images.Upsert(image, GalleryEditPermit.Unrestricted, TestContext.Current.CancellationToken);
        await using var factory = CatalogApiTestHost.Create(tours, images, MediaObjectStoreTestFactory.Create());
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, "Operator");

        // Act
        using var response = await client.PostIfMatch(new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-draft", UriKind.Relative),
            new PublicMediaImageAccessibilityDraftRequest { Language = language }, ConditionalRequests.FirstVersion, TestContext.Current.CancellationToken);
        var saved = await images.GetImage(image.Id, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        saved.ShouldNotBeNull();
        saved.AltText.ShouldBe("Existing text");
        saved.RequiresHumanReview.ShouldBeFalse();
        saved.AccessibilityTexts.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reviewing_a_shared_image_requires_publication_permission_for_every_linked_tour(bool publishedFirst)
    {
        // Arrange
        var draftId = Guid.CreateVersion7();
        var publishedId = Guid.CreateVersion7();
        var tours = new TestCatalogTourReadModelStore();
        await tours.UpsertDraft(new CatalogTourDraftReadModel(draftId, Guid.CreateVersion7(), "DRAFT", "Draft", "draft", false, 1, TimeProvider.System.GetUtcNow()), TestContext.Current.CancellationToken);
        await tours.UpsertDraft(new CatalogTourDraftReadModel(publishedId, Guid.CreateVersion7(), "PUBLISHED", "Published", "published", true, 2, TimeProvider.System.GetUtcNow()), TestContext.Current.CancellationToken);
        var imageResult = PublicMediaImage.Create(new PublicMediaImageMetadata
        {
            Id = Guid.CreateVersion7(),
            SourceObjectKey = "source.jpg",
            Checksum = "sha256:shared",
            ContentType = "image/jpeg",
            FileSizeBytes = 100,
            Dimensions = new MediaImageDimensions(100, 100),
            ProcessingStatus = MediaImageProcessingStatus.Ready,
            AltText = "Shared image"
        }, [new MediaImageResponsiveVariant("public.jpg", 100, 100, "image/jpeg", 100)], [],
            publishedFirst ? [new MediaImageTourLink(publishedId, 0, true), new MediaImageTourLink(draftId, 0, true)] : [new MediaImageTourLink(draftId, 0, true), new MediaImageTourLink(publishedId, 0, true)]);
        imageResult.IsSuccess.ShouldBeTrue();
        var image = imageResult.Value;
        var images = new TestPublicMediaImageStore();
        await images.Upsert(image, GalleryEditPermit.Unrestricted, TestContext.Current.CancellationToken);
        await using var factory = CatalogApiTestHost.Create(tours, images, MediaObjectStoreTestFactory.Create());
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, "Operator");

        // Act
        using var response = await client.PutIfMatch(new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-review", UriKind.Relative),
            new PublicMediaImageAccessibilityReviewRequest { AltText = "Unapproved public replacement" }, ConditionalRequests.FirstVersion, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        image.AltText.ShouldBe("Shared image");
    }

    [Theory]
    [InlineData("upload", true, false, HttpStatusCode.Forbidden)]
    [InlineData("review", true, false, HttpStatusCode.Forbidden)]
    [InlineData("draft", true, false, HttpStatusCode.Forbidden)]
    [InlineData("upload", false, false, HttpStatusCode.Forbidden)]
    [InlineData("review", false, false, HttpStatusCode.Forbidden)]
    [InlineData("draft", false, false, HttpStatusCode.Forbidden)]
    [InlineData("upload", true, true, HttpStatusCode.Created)]
    [InlineData("review", true, true, HttpStatusCode.OK)]
    public async Task Gallery_writer_edits_require_a_current_hidden_public_projection(string operation, bool visible, bool caughtUp, HttpStatusCode expectedStatus)
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var tour = new CatalogTourDraftReadModel(tourId, Guid.CreateVersion7(), "UNPUBLISH-PENDING", "Unpublish Pending", "unpublish-pending", visible, 1, TimeProvider.System.GetUtcNow());
        var tours = new TestCatalogTourReadModelStore();
        await tours.UpsertDraft(tour, TestContext.Current.CancellationToken);
        var events = new TestEventStore();
        events.SeedTour(tour);
        _ = await events.Append(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId), ExpectedStreamRevision.From(StreamRevision.From(visible ? 3 : 1)),
            visible ? [new CatalogTourUnpublished(tourId)] : [new CatalogTourPublished(tourId), new CatalogTourUnpublished(tourId)], TestContext.Current.CancellationToken);
        if (caughtUp)
        {
            _ = await tours.SetPublicationStatus(tourId, false, 4, 4, TimeProvider.System.GetUtcNow(), TestContext.Current.CancellationToken);
        }
        var image = PublicMediaImageTestFactory.CreateReadyImage(tourId, "source.jpg", "public.jpg", "sha256:pending", "Existing published text", 0, true);
        var images = new TestPublicMediaImageStore();
        await images.Upsert(image, GalleryEditPermit.Unrestricted, TestContext.Current.CancellationToken);
        await using var factory = CatalogApiTestHost.Create(tours, images, events);
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, "Operator");
        using var content = new MultipartFormDataContent();
        using var file = new ByteArrayContent(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAD0lEQVR4nGNgSDsDRXAWAEMEBy263W6BAAAAAElFTkSuQmCC"));
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(file, "file", "tour.png");
        content.Add(new StringContent(Guid.CreateVersion7().ToString()), "imageId");
        content.Add(new StringContent("Unapproved public image"), "altText");

        // Act
        using var response = operation switch
        {
            "upload" => await client.PostAsync(new Uri($"/api/v1/catalog/tours/{tourId}/images", UriKind.Relative), content, TestContext.Current.CancellationToken),
            "review" => await client.PutIfMatch(new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-review", UriKind.Relative),
                new PublicMediaImageAccessibilityReviewRequest { AltText = "Unapproved public replacement" }, ConditionalRequests.FirstVersion, TestContext.Current.CancellationToken),
            _ => await client.PostIfMatch(new Uri($"/api/v1/catalog/media/images/{image.Id}/accessibility-draft", UriKind.Relative),
                new PublicMediaImageAccessibilityDraftRequest { Language = PublicContentLanguageTags.EnglishUnitedStates }, ConditionalRequests.FirstVersion, TestContext.Current.CancellationToken)
        };
        var saved = await images.ListByTour(tourId, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        if (expectedStatus == HttpStatusCode.Forbidden)
        {
            saved.ShouldHaveSingleItem().AltText.ShouldBe("Existing published text");
        }
    }
}
