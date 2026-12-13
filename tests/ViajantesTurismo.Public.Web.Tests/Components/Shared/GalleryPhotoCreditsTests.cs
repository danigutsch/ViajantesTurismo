using Microsoft.AspNetCore.Http;
using SharedKernel.ContentRights;
using ViajantesTurismo.Public.Web.Components.Shared;

namespace ViajantesTurismo.Public.Web.Tests.Components.Shared;

[TestScope(TestScope.Unit)]
public sealed class GalleryPhotoCreditsTests
{
    [Theory]
    [InlineData(CatalogPhotoCreditLicense.CcBy, "/en/", "CC BY")]
    [InlineData(CatalogPhotoCreditLicense.CcBySa, "/en/", "CC BY-SA")]
    [InlineData(CatalogPhotoCreditLicense.CcByNd, "/en/", "CC BY-ND")]
    [InlineData(CatalogPhotoCreditLicense.CcByNc, "/en/", "CC BY-NC")]
    [InlineData(CatalogPhotoCreditLicense.CcByNcSa, "/en/", "CC BY-NC-SA")]
    [InlineData(CatalogPhotoCreditLicense.CcByNcNd, "/en/", "CC BY-NC-ND")]
    [InlineData(CatalogPhotoCreditLicense.Cc0, "/en/", "CC0")]
    [InlineData(CatalogPhotoCreditLicense.PublicDomainMark, "/en/", "Public Domain Mark")]
    [InlineData(CatalogPhotoCreditLicense.PublicDomainMark, "/pt/", "Marca de Domínio Público")]
    [InlineData(CatalogPhotoCreditLicense.Copyright, "/en/", "All rights reserved")]
    [InlineData(CatalogPhotoCreditLicense.Copyright, "/pt/", "Todos os direitos reservados")]
    [InlineData(CatalogPhotoCreditLicense.CustomTerms, "/en/", "Rights holder's terms")]
    [InlineData(CatalogPhotoCreditLicense.CustomTerms, "/pt/", "Termos do titular")]
    [InlineData(CatalogPhotoCreditLicense.Permission, "/en/", "Used with permission")]
    [InlineData(CatalogPhotoCreditLicense.Permission, "/pt/", "Usado com permissão")]
    [InlineData(CatalogPhotoCreditLicense.Unknown, "/en/", null)]
    public void Each_license_has_a_localized_terms_label(CatalogPhotoCreditLicense license, string path, string? expectedLabel)
    {
        // Arrange
        var credits = new GalleryPhotoCredits(PublicPageCulture.FromPath(new PathString(path)));
        var photo = GalleryPhotoCreditsTestData.Photo(GalleryPhotoCreditsTestData.Credit(license));

        // Act
        var item = credits.Item(photo);

        // Assert
        item.ShouldNotBeNull().TermsLabel.ShouldBe(expectedLabel);
    }

    [Fact]
    public void A_recognized_license_label_carries_its_version_and_the_original_title_stays_apart_from_the_photo_label()
    {
        // Arrange
        var credits = new GalleryPhotoCredits(PublicPageCulture.FromPath(new PathString("/en/")));
        var credit = GalleryPhotoCreditsTestData.Credit(CatalogPhotoCreditLicense.CcBy) with
        {
            LicenseTermsUrl = new Uri("https://creativecommons.org/licenses/by/4.0/"),
            CreatorKind = CatalogPhotoCreditCreatorKind.Organization,
        };
        var photo = GalleryPhotoCreditsTestData.Photo(credit);

        // Act
        var item = credits.Item(photo);

        // Assert
        var shown = item.ShouldNotBeNull();
        shown.TermsLabel.ShouldBe("CC BY 4.0");
        shown.Title.ShouldBe("Sunset over the ridge");
        shown.Credit.Title.ShouldBe("Por do sol na Serra");
        shown.Id.ShouldBe($"photo-credit-{photo.Id:N}");
    }

    [Theory]
    [InlineData("", "Riders on the ridge", "/en/", "Riders on the ridge")]
    [InlineData("", "", "/en/", "Photo")]
    [InlineData("", "", "/pt/", "Foto")]
    public void A_photo_without_a_caption_is_labelled_by_its_description(string caption, string altText, string path, string expectedLabel)
    {
        // Arrange
        var credits = new GalleryPhotoCredits(PublicPageCulture.FromPath(new PathString(path)));
        var photo = GalleryPhotoCreditsTestData.Photo(GalleryPhotoCreditsTestData.Credit(CatalogPhotoCreditLicense.CcBy)) with
        {
            Caption = caption,
            AltText = altText,
        };

        // Act
        var item = credits.Item(photo);

        // Assert
        item.ShouldNotBeNull().Title.ShouldBe(expectedLabel);
    }

    [Fact]
    public void A_photo_without_a_credit_or_with_a_credit_that_fails_validation_shows_none()
    {
        // Arrange
        var credits = new GalleryPhotoCredits(PublicPageCulture.FromPath(new PathString("/en/")));
        var mismatched = GalleryPhotoCreditsTestData.Credit(CatalogPhotoCreditLicense.CcBySa) with
        {
            LicenseTermsUrl = new Uri("https://creativecommons.org/licenses/by/4.0/"),
        };
        var unreadableName = GalleryPhotoCreditsTestData.Credit(CatalogPhotoCreditLicense.CcBy) with
        {
            CreatorName = "Line one\nLine two",
        };

        // Act
        var withoutCredit = credits.Item(GalleryPhotoCreditsTestData.Photo(null));
        var withMismatchedTerms = credits.Item(GalleryPhotoCreditsTestData.Photo(mismatched));
        var withUnreadableName = credits.Item(GalleryPhotoCreditsTestData.Photo(unreadableName));

        // Assert
        withoutCredit.ShouldBeNull();
        withMismatchedTerms.ShouldBeNull();
        withUnreadableName.ShouldBeNull();
    }

    [Theory]
    [InlineData("/en/", "Credit details")]
    [InlineData("/pt/", "Detalhes do crédito")]
    public void Credit_labels_follow_the_page_language(string path, string expectedDetails)
    {
        // Arrange
        var credits = new GalleryPhotoCredits(PublicPageCulture.FromPath(new PathString(path)));

        // Act
        var labels = credits.Labels;

        // Assert
        labels.Details.ShouldBe(expectedDetails);
    }

    [Fact]
    public void A_credit_without_a_source_or_an_established_creator_kind_is_still_shown()
    {
        // Arrange
        var credits = new GalleryPhotoCredits(PublicPageCulture.FromPath(new PathString("/en/")));
        var credit = GalleryPhotoCreditsTestData.Credit(CatalogPhotoCreditLicense.Copyright) with
        {
            CreatorKind = CatalogPhotoCreditCreatorKind.Unknown,
            SourceUrl = null,
        };

        // Act
        var item = credits.Item(GalleryPhotoCreditsTestData.Photo(credit));

        // Assert
        var shown = item.ShouldNotBeNull().Credit;
        shown.OriginalSourceUrl.ShouldBeNull();
        var creator = shown.Parties.ShouldHaveSingleItem();
        creator.Name.ShouldBe("Ana Silva");
        creator.EntityKind.ShouldBe(ContentCreditEntityKind.Unknown);
    }
}
