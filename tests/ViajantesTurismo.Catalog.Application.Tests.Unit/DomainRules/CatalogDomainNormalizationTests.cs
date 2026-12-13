using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.DomainRules;

/// <summary>Verifies how Catalog domain values treat missing, blank and repeated input.</summary>
public sealed class CatalogDomainNormalizationTests
{
    [Fact]
    public void A_credit_whose_creator_name_is_missing_is_rejected_as_a_required_name()
    {
        // Arrange
        var fields = PhotoCreditTestData.Fields() with
        {
            CreatorName = null!
        };

        // Act
        var result = PhotoCredit.Record(Guid.CreateVersion7(), fields);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["CreatorName"].ShouldBe(["The credit name is required."]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_credit_without_a_work_title_stores_no_title(string? workTitle)
    {
        // Act
        var result = PhotoCredit.Record(Guid.CreateVersion7(), PhotoCreditTestData.Fields(workTitle: workTitle));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.WorkTitle.ShouldBeNull();
        result.Value.Fields.WorkTitle.ShouldBeNull();
    }

    [Fact]
    public void A_presentation_without_a_slug_is_rejected_on_the_slug_field()
    {
        // Act
        var result = CatalogTourPresentation.Create("Andes", slug: null, "Ride the Andes.", null, null, null, null);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldContain("Slug");
    }

    [Fact]
    public void Retiring_a_tour_again_with_the_same_retirement_records_nothing_more()
    {
        // Arrange
        var adminTourId = Guid.CreateVersion7();
        var retirementId = Guid.CreateVersion7();
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), adminTourId, "andes-2026", "Andes 2026", Guid.CreateVersion7());
        tour.Retire(adminTourId, retirementId);
        var recorded = tour.GetUncommittedEvents().Count;

        // Act
        tour.Retire(adminTourId, retirementId);

        // Assert
        tour.GetUncommittedEvents().Count.ShouldBe(recorded);
        tour.RetirementId.ShouldBe(retirementId);
    }

    [Fact]
    public void A_decorative_photo_is_mapped_for_the_gallery_with_empty_alternative_text()
    {
        // Arrange
        var image = PublicMediaImage.Create(
            new PublicMediaImageMetadata
            {
                Id = Guid.CreateVersion7(),
                SourceObjectKey = "media/source.jpg",
                Checksum = "sha256:abc",
                ContentType = "image/jpeg",
                FileSizeBytes = 2048,
                Dimensions = new MediaImageDimensions(1200, 800),
                ProcessingStatus = MediaImageProcessingStatus.Ready,
                AltText = string.Empty,
                IsDecorative = true
            },
            [new MediaImageResponsiveVariant("media/one-640.jpg", 640, 427, "image/jpeg", 1024)],
            ["catalog"],
            [new MediaImageTourLink(PublicMediaImageRuleTestData.TourId, 0, true)]).Value;

        // Act
        var photo = CatalogGalleryProjection.MapPhoto(image, PublicContentCultures.EnglishUnitedStates, 0, isCover: true, credit: null);

        // Assert
        photo.ShouldNotBeNull().AltText.ShouldBe(string.Empty);
        photo.IsDecorative.ShouldBeTrue();
    }
}
