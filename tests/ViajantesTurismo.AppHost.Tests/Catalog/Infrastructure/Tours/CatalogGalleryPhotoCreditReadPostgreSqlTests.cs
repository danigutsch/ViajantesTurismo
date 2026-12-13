using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Verifies the public Gallery reads load only published photo credits from the applied Catalog schema.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class CatalogGalleryPhotoCreditReadPostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task Only_published_credits_reach_album_photos_and_covers_and_withdrawn_credits_disappear()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedPublishableDraft(ct);
        var cover = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "cover.jpg", "cover-640.jpg", "sha256:cover", "Cover", 0, true);
        var second = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "second.jpg", "second-640.jpg", "sha256:second", "Second", 1, false);
        var approved = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "approved.jpg", "approved-640.jpg", "sha256:approved", "Approved", 2, false);
        var recorded = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "recorded.jpg", "recorded-640.jpg", "sha256:recorded", "Recorded", 3, false);
        scenario.Database.PublicMediaImages.AddRange(cover, second, approved, recorded);
        await scenario.Database.SaveChangesAsync(ct);
        var placed = await scenario.Writer.ChangeGallery(
            tour.Id, [cover.Id, second.Id, approved.Id, recorded.Id], cover.Id, 2, canPublish: false, ct);
        placed.IsSuccess.ShouldBeTrue();
        var published = await scenario.Writer.Publish(tour.Id, 3, ct);
        published.IsSuccess.ShouldBeTrue();
        await scenario.Runner.Project(ct);
        await scenario.ReviewPhotoCredit(cover.Id, "Cover Author", PhotoCreditStatus.Published, ct);
        await scenario.ReviewPhotoCredit(second.Id, "Second Author", PhotoCreditStatus.Published, ct);
        await scenario.ReviewPhotoCredit(approved.Id, "Approved Author", PhotoCreditStatus.Approved, ct);
        await scenario.ReviewPhotoCredit(recorded.Id, "Recorded Author", PhotoCreditStatus.Recorded, ct);
        var culture = PublicContentCultures.Supported.Default;

        // Act
        var indexBefore = await scenario.PublicGallery.ListAlbums(culture, null, ct);
        var albumBefore = await scenario.PublicGallery.GetAlbum(tour.Slug, culture, null, ct);
        var withdrawnCover = await scenario.PhotoCredits.Withdraw(cover.Id, "sole-admin", ct);
        var withdrawnSecond = await scenario.PhotoCredits.Withdraw(second.Id, "sole-admin", ct);
        var indexAfter = await scenario.PublicGallery.ListAlbums(culture, null, ct);
        var albumAfter = await scenario.PublicGallery.GetAlbum(tour.Slug, culture, null, ct);

        // Assert
        var coverBefore = indexBefore.ShouldNotBeNull().Albums.ShouldHaveSingleItem().Cover;
        coverBefore.Id.ShouldBe(cover.Id);
        var coverCredit = coverBefore.Credit.ShouldNotBeNull();
        coverCredit.CreatorName.ShouldBe("Cover Author");
        coverCredit.WorkTitle.ShouldBe("Sunrise over Serra");
        var photosBefore = albumBefore.ShouldNotBeNull().Photos;
        photosBefore.Select(photo => photo.Id).ShouldBe([cover.Id, second.Id, approved.Id, recorded.Id]);
        photosBefore.Select(photo => photo.Credit?.CreatorName).ShouldBe(["Cover Author", "Second Author", null, null]);
        withdrawnCover.IsSuccess.ShouldBeTrue();
        withdrawnSecond.IsSuccess.ShouldBeTrue();
        var coverAfter = indexAfter.ShouldNotBeNull().Albums.ShouldHaveSingleItem().Cover;
        coverAfter.Id.ShouldBe(cover.Id);
        coverAfter.Credit.ShouldBeNull();
        var photosAfter = albumAfter.ShouldNotBeNull().Photos;
        photosAfter.Select(photo => photo.Id).ShouldBe([cover.Id, second.Id, approved.Id, recorded.Id]);
        photosAfter.Select(photo => photo.Credit?.CreatorName).ShouldBe([null, null, null, null]);
    }
}
