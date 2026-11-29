using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.ApiServiceTests.Media;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class PublicGalleryPhotoCreditTests
{
    private const string Slug = "rights-fixture";
    private const string Caption = "Sunset over the ridge";
    private const string Attribution = "Unreviewed creator marker CC BY 4.0";
    private const string Copyright = "Unreviewed copyright marker";

    [Fact]
    public async Task An_unreviewed_photo_shows_no_credit_and_keeps_legacy_wording_private()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto(Slug, Caption, Attribution, Copyright, ct);
        using var catalog = scope.CreateDirectCatalogCaller(IPAddress.Loopback);
        using var visitor = scope.CreateVisitor(IPAddress.Loopback);

        // Act
        var gallery = await PublicGalleryPages.Read(catalog, visitor, Slug, ct);

        // Assert
        gallery.AlbumPhoto.GetProperty("id").GetGuid().ShouldBe(imageId);
        gallery.HasCredit.ShouldBeFalse();
        gallery.Html.ShouldContain("alt=\"Reviewed gallery photo\"", StringComparison.Ordinal);
        gallery.Html.ShouldContain(Caption, StringComparison.Ordinal);
        gallery.Html.ShouldNotContain("site-photo-credit", StringComparison.Ordinal);
        gallery.Html.ShouldNotContain("\"@type\":\"ImageObject\"", StringComparison.Ordinal);
        gallery.Bodies.ShouldAllSatisfy(body =>
        {
            body.ShouldNotContain(Attribution, StringComparison.Ordinal);
            body.ShouldNotContain(Copyright, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task A_published_credit_reaches_the_visible_credit_and_image_metadata_with_its_original_title()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto(Slug, Caption, Attribution, Copyright, ct);
        using var admin = scope.CreateCatalogCaller("Admin");
        using var catalog = scope.CreateDirectCatalogCaller(IPAddress.Loopback);
        using var visitor = scope.CreateVisitor(IPAddress.Loopback);
        await PhotoCreditRequests.Publish(admin, imageId, PhotoCreditRequests.Credit(), ct);

        // Act
        var gallery = await PublicGalleryPages.Read(catalog, visitor, Slug, ct);

        // Assert
        var credit = gallery.AlbumPhoto.GetProperty("credit");
        credit.GetProperty("creatorName").GetString().ShouldBe("Ana Silva");
        credit.GetProperty("workTitle").GetString().ShouldBe("Por do sol na Serra");
        credit.GetProperty("license").GetString().ShouldBe("CcBy");
        gallery.AlbumPhoto.GetProperty("caption").GetString().ShouldBe(Caption);
        gallery.Html.ShouldContain("site-photo-credit", StringComparison.Ordinal);
        gallery.Html.ShouldContain("<cite>Por do sol na Serra</cite>", StringComparison.Ordinal);
        gallery.Html.ShouldContain("Ana Silva", StringComparison.Ordinal);
        gallery.Html.ShouldContain("href=\"https://creativecommons.org/licenses/by/4.0/\"", StringComparison.Ordinal);
        var metadata = gallery.ImageMetadata.ShouldHaveSingleItem();
        metadata.GetProperty("contentUrl").GetString().ShouldBe($"https://public.test/catalog/media/{imageId}/640/jpg");
        metadata.GetProperty("creator").EnumerateArray().ShouldHaveSingleItem().GetProperty("name").GetString().ShouldBe("Ana Silva");
        metadata.GetProperty("license").GetString().ShouldBe("https://creativecommons.org/licenses/by/4.0/");
        gallery.Bodies.ShouldAllSatisfy(body =>
        {
            body.ShouldNotContain(Attribution, StringComparison.Ordinal);
            body.ShouldNotContain(Copyright, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task An_approved_credit_that_is_not_published_stays_out_of_public_output()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto(Slug, Caption, Attribution, Copyright, ct);
        using var admin = scope.CreateCatalogCaller("Admin");
        using var catalog = scope.CreateDirectCatalogCaller(IPAddress.Loopback);
        using var visitor = scope.CreateVisitor(IPAddress.Loopback);
        using (var recorded = await PhotoCreditRequests.Record(admin, imageId, PhotoCreditRequests.Credit(creatorName: "Unpublished creator marker"), ct))
        {
            recorded.EnsureSuccessStatusCode();
        }

        using (var approved = await PhotoCreditRequests.Transition(admin, imageId, "approve", ct))
        {
            approved.EnsureSuccessStatusCode();
        }

        // Act
        var gallery = await PublicGalleryPages.Read(catalog, visitor, Slug, ct);

        // Assert
        gallery.HasCredit.ShouldBeFalse();
        gallery.ImageMetadata.ShouldBeEmpty();
        gallery.Bodies.ShouldAllSatisfy(body =>
        {
            body.ShouldNotContain("Unpublished creator marker", StringComparison.Ordinal);
            body.ShouldNotContain("Por do sol na Serra", StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task A_withdrawn_credit_leaves_public_output_at_once_while_the_photo_and_audit_remain()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto(Slug, Caption, Attribution, Copyright, ct);
        using var admin = scope.CreateCatalogCaller("Admin");
        using var catalog = scope.CreateDirectCatalogCaller(IPAddress.Loopback);
        using var visitor = scope.CreateVisitor(IPAddress.Loopback);
        await PhotoCreditRequests.Publish(admin, imageId, PhotoCreditRequests.Credit(), ct);
        var before = await PublicGalleryPages.Read(catalog, visitor, Slug, ct);

        // Act
        using var withdrawn = await PhotoCreditRequests.Transition(admin, imageId, "withdraw", ct);
        var after = await PublicGalleryPages.Read(catalog, visitor, Slug, ct);

        // Assert
        withdrawn.StatusCode.ShouldBe(HttpStatusCode.OK);
        before.HasCredit.ShouldBeTrue();
        after.HasCredit.ShouldBeFalse();
        after.ImageMetadata.ShouldBeEmpty();
        after.AlbumPhoto.GetProperty("id").GetGuid().ShouldBe(imageId);
        after.Html.ShouldContain("alt=\"Reviewed gallery photo\"", StringComparison.Ordinal);
        after.Bodies.ShouldAllSatisfy(body =>
        {
            body.ShouldNotContain("Ana Silva", StringComparison.Ordinal);
            body.ShouldNotContain("Por do sol na Serra", StringComparison.Ordinal);
        });
        var review = await withdrawn.Content.ReadFromJsonAsync<CatalogPhotoCreditReviewDto>(ct);
        review.ShouldNotBeNull().Status.ShouldBe(CatalogPhotoCreditStatus.Withdrawn);
        review.Audit.Select(entry => entry.Operation).ShouldBe([
            CatalogPhotoCreditOperation.Record,
            CatalogPhotoCreditOperation.Approve,
            CatalogPhotoCreditOperation.Publish,
            CatalogPhotoCreditOperation.Withdraw,
        ]);
        scope.PhotoCredits.AuditRecords.Count.ShouldBe(4);
    }
}
