using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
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
        await using var scenario = await GalleryBoundaryScenario.BoundaryTour(published, publicationPending);
        using var client = scenario.CreateClientAs(role);
        using var content = TourImageForms.WithAltText(MediaUploadKestrelScenario.Png, "New gallery content");

        // Act
        using var response = await client.PostAsync(CatalogTourRoutes.Images(scenario.TourId), content, TestContext.Current.CancellationToken);
        var stored = await scenario.Images.ListByTour(scenario.TourId, TestContext.Current.CancellationToken);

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
        await using var scenario = await GalleryBoundaryScenario.BoundaryTour(published, publicationPending);
        var image = await scenario.AddReadyImage("source.jpg", "public.jpg", "sha256:boundary", "Existing text");
        using var client = scenario.CreateClientAs(role);

        // Act
        using var response = await client.PutIfMatch(CatalogMediaRoutes.AccessibilityReview(image.Id),
            new PublicMediaImageAccessibilityReviewRequest { Language = language, AltText = "Replacement public text", Caption = "Replacement caption" }, ConditionalRequests.FirstVersion, TestContext.Current.CancellationToken);
        var saved = await scenario.Images.GetImage(image.Id, TestContext.Current.CancellationToken);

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
        await tours.SeedPublished(tourId, "TOUR-DRAFT", "Draft Tour", "draft-tour");
        var image = PublicMediaImageTestFactory.CreateReadyImage(tourId, "source.jpg", "public.jpg", "sha256:draft", "Existing text");
        var images = new TestPublicMediaImageStore();
        await images.Upsert(image, GalleryEditPermit.Unrestricted, TestContext.Current.CancellationToken);
        await using var factory = CatalogApiTestHost.Create(tours, images, MediaObjectStoreTestFactory.Create());
        using var client = factory.CreateClientAs("Operator");

        // Act
        using var response = await client.PostIfMatch(CatalogMediaRoutes.AccessibilityDraft(image.Id),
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
        await tours.SeedUnpublished(draftId, "DRAFT", "Draft", "draft");
        await tours.SeedPublished(publishedId, "PUBLISHED", "Published", "published", position: 2);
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
            publishedFirst ? [new MediaImageTourLink(publishedId), new MediaImageTourLink(draftId)] : [new MediaImageTourLink(draftId), new MediaImageTourLink(publishedId)]);
        imageResult.IsSuccess.ShouldBeTrue();
        var image = imageResult.Value;
        var images = new TestPublicMediaImageStore();
        await images.Upsert(image, GalleryEditPermit.Unrestricted, TestContext.Current.CancellationToken);
        await using var factory = CatalogApiTestHost.Create(tours, images, MediaObjectStoreTestFactory.Create());
        using var client = factory.CreateClientAs("Operator");

        // Act
        using var response = await client.PutIfMatch(CatalogMediaRoutes.AccessibilityReview(image.Id),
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
        await using var scenario = await GalleryBoundaryScenario.UnpublishPendingTour(visible, caughtUp);
        var image = await scenario.AddReadyImage("source.jpg", "public.jpg", "sha256:pending", "Existing published text");
        using var client = scenario.CreateClientAs("Operator");
        using var content = TourImageForms.WithAltText(MediaUploadKestrelScenario.Png, "Unapproved public image");

        // Act
        using var response = operation switch
        {
            "upload" => await client.PostAsync(CatalogTourRoutes.Images(scenario.TourId), content, TestContext.Current.CancellationToken),
            "review" => await client.PutIfMatch(CatalogMediaRoutes.AccessibilityReview(image.Id),
                new PublicMediaImageAccessibilityReviewRequest { AltText = "Unapproved public replacement" }, ConditionalRequests.FirstVersion, TestContext.Current.CancellationToken),
            _ => await client.PostIfMatch(CatalogMediaRoutes.AccessibilityDraft(image.Id),
                new PublicMediaImageAccessibilityDraftRequest { Language = PublicContentLanguageTags.EnglishUnitedStates }, ConditionalRequests.FirstVersion, TestContext.Current.CancellationToken)
        };
        var saved = await scenario.Images.ListByTour(scenario.TourId, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        if (expectedStatus == HttpStatusCode.Forbidden)
        {
            saved.ShouldHaveSingleItem().AltText.ShouldBe("Existing published text");
        }
    }
}
