using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Testing.Infrastructure;
using ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Media;

/// <summary>Verifies how the Catalog store reads an image and replaces the one that its caller read.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class PublicMediaImageStorePostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task Replacing_the_image_that_was_read_keeps_everything_but_the_reviewed_text()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tourId = Guid.CreateVersion7();
        var firstDraftAt = new DateTimeOffset(2026, 10, 21, 10, 0, 0, TimeSpan.Zero);
        var regeneratedAt = firstDraftAt.AddHours(1);
        var pending = PublicMediaImageTestFactory.CreateReadyImage(tourId, "one.jpg", "one-640.jpg", "sha256:one", "One", 1, isCover: false);
        var image = pending.CompleteProcessing(pending.Dimensions,
        [
            new MediaImageResponsiveVariant("one-320.jpg", 320, 213, "image/jpeg", 512, 0),
            new MediaImageResponsiveVariant("one-640.jpg", 640, 427, "image/jpeg", 1024, 1)
        ]).Value;
        image.SetAiDraftAccessibilityText(PublicContentCultures.PortugueseBrazil, "Uma praia", null, firstDraftAt).IsSuccess.ShouldBeTrue();
        image.SetAiDraftAccessibilityText(PublicContentCultures.EnglishUnitedStates, "A beach", null, firstDraftAt).IsSuccess.ShouldBeTrue();
        image.SetAiDraftAccessibilityText(PublicContentCultures.EnglishUnitedStates, "A blue sea", null, regeneratedAt).IsSuccess.ShouldBeTrue();
        await scenario.Images.Upsert(image, GalleryEditPermit.Unrestricted, ct);
        var drafted = await scenario.ReadImage(image.Id, ct);
        var drafts = drafted.AccessibilityTexts.ToDictionary(text => text.Language, text => text.PendingDraftCreatedAt);

        // Act
        drafted.SetReviewedAccessibilityText(PublicContentCultures.EnglishUnitedStates, "A calm sea", "At noon", false).IsSuccess.ShouldBeTrue();
        await scenario.Images.Upsert(drafted, GalleryEditPermit.Unrestricted, ct);
        var reviewed = await scenario.ReadImage(image.Id, ct);

        // Assert
        drafts[PublicContentCultures.EnglishUnitedStates].ShouldBe(regeneratedAt);
        drafts[PublicContentCultures.PortugueseBrazil].ShouldBe(firstDraftAt);
        reviewed.Version.ShouldBe(drafted.Version + 1);
        reviewed.AltText.ShouldBe("A calm sea");
        reviewed.Caption.ShouldBe("At noon");
        reviewed.TourLinks.ShouldHaveSingleItem().DisplayOrder.ShouldBe(1);
        reviewed.ResponsiveVariants.Select(variant => variant.Width).ShouldBe([320, 640]);
        reviewed.AccessibilityTexts.Count.ShouldBe(2);
        reviewed.AccessibilityTexts.ShouldHaveSingleItem(text => text.Language == PublicContentCultures.EnglishUnitedStates)
            .PendingDraftCreatedAt.ShouldBeNull();
        var portuguese = reviewed.AccessibilityTexts.ShouldHaveSingleItem(text => text.Language == PublicContentCultures.PortugueseBrazil);
        portuguese.AltText.ShouldBe("Uma praia");
        portuguese.RequiresHumanReview.ShouldBeTrue();
        portuguese.IsAiGenerated.ShouldBeTrue();
        portuguese.PendingDraftCreatedAt.ShouldBe(firstDraftAt);
    }

    [Fact]
    public async Task An_image_that_changed_after_it_was_read_is_not_replaced()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var first = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var second = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var image = PublicMediaImageTestFactory.CreateReadyImage(Guid.CreateVersion7(), "one.jpg", "one-640.jpg", "sha256:one", "One", 0, isCover: true);
        await first.Images.Upsert(image, GalleryEditPermit.Unrestricted, ct);
        var stale = await first.ReadImage(image.Id, ct);
        var changed = await second.ReadImage(image.Id, ct);
        changed.SetReviewedAccessibilityText(PublicContentCultures.EnglishUnitedStates, "Reviewed", null, false).IsSuccess.ShouldBeTrue();
        await second.Images.Upsert(changed, GalleryEditPermit.Unrestricted, ct);

        // Act
        var reload = await first.ReadImage(image.Id, ct);
        Func<Task> save = async () => await first.Images.Upsert(stale, GalleryEditPermit.Unrestricted, ct);

        // Assert
        reload.AltText.ShouldBe("Reviewed");
        _ = await save.ShouldThrow<MediaImageChangedException>();
        var stored = await second.ReadImage(image.Id, ct);
        stored.AltText.ShouldBe("Reviewed");
    }

    [Fact]
    public async Task An_image_that_was_deleted_after_it_was_read_is_not_created_again()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var image = PublicMediaImageTestFactory.CreateReadyImage(Guid.CreateVersion7(), "one.jpg", "one-640.jpg", "sha256:one", "One", 0, isCover: true);
        await scenario.Images.Upsert(image, GalleryEditPermit.Unrestricted, ct);
        var read = await scenario.ReadImage(image.Id, ct);
        scenario.Database.RemoveRange(scenario.Database.PublicMediaImages.Local);
        await scenario.Database.SaveChangesAsync(ct);

        // Act
        Func<Task> save = async () => await scenario.Images.Upsert(read, GalleryEditPermit.Unrestricted, ct);

        // Assert
        _ = await save.ShouldThrow<MediaImageChangedException>();
        var stored = await scenario.Images.GetImage(image.Id, ct);
        stored.ShouldBeNull();
    }

    [Fact]
    public async Task The_images_of_a_tour_start_with_the_cover_and_every_stored_object_is_listed_once()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tourId = Guid.CreateVersion7();
        var regular = PublicMediaImageTestFactory.CreateReadyImage(tourId, "shared.jpg", "regular-640.jpg", "sha256:one", "One", 1, isCover: false);
        var cover = PublicMediaImageTestFactory.CreateReadyImage(tourId, "shared.jpg", "cover-640.jpg", "sha256:one", "Two", 2, isCover: true);
        await scenario.Images.Upsert(regular, GalleryEditPermit.Unrestricted, ct);
        await scenario.Images.Upsert(cover, GalleryEditPermit.Unrestricted, ct);

        // Act
        var images = await scenario.Images.ListByTour(tourId, ct);
        var keys = await scenario.Images.ListReferencedObjectKeys(ct);

        // Assert
        images.Select(image => image.Id).ShouldBe([cover.Id, regular.Id]);
        keys.ShouldBe(["cover-640.jpg", "regular-640.jpg", "shared.jpg"]);
    }
}
