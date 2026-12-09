using ViajantesTurismo.Catalog.Domain;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.UnitTests.DomainRules;

/// <summary>Verifies the metadata rules, gallery ordering and localized accessibility rules of public media images.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class PublicMediaImageCreationRuleTests
{
    [Fact]
    public void Image_requires_a_positive_file_size()
    {
        // Act
        var result = PublicMediaImageRuleTestData.Create(fileSizeBytes: 0);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["FileSizeBytes"].ShouldBe(["File size must be positive."]);
    }

    [Fact]
    public void Image_requires_positive_dimensions()
    {
        // Act
        var result = PublicMediaImageRuleTestData.Create(width: 0);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["Dimensions"].ShouldBe(["Dimensions must be positive."]);
    }

    [Theory]
    [InlineData(MediaImageProcessingStatus.None)]
    [InlineData((MediaImageProcessingStatus)999)]
    public void Image_requires_a_known_processing_status(MediaImageProcessingStatus status)
    {
        // Act
        var result = PublicMediaImageRuleTestData.Create(status: status);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["ProcessingStatus"].ShouldBe(["Processing status is required."]);
    }

    [Theory]
    [InlineData(" ", "Checksum is required.")]
    [InlineData(null, "Checksum cannot exceed 128 characters.")]
    public void Image_requires_a_checksum_within_the_length_limit(string? checksum, string message)
    {
        // Arrange
        var value = checksum ?? new string('a', CatalogDomainLimits.MaxChecksumLength + 1);

        // Act
        var result = PublicMediaImageRuleTestData.Create(checksum: value);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["Checksum"].ShouldBe([message]);
    }

    [Fact]
    public void Image_rejects_a_caption_beyond_the_length_limit()
    {
        // Act
        var result = PublicMediaImageRuleTestData.Create(caption: new string('c', CatalogDomainLimits.MaxCaptionLength + 1));

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["Caption"].ShouldBe(["Caption cannot exceed 256 characters."]);
    }

    [Fact]
    public void Image_that_is_not_decorative_requires_alt_text()
    {
        // Act
        var result = PublicMediaImageRuleTestData.Create(altText: " ");

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["AltText"]
            .ShouldBe(["Alt text is required unless the image is decorative."]);
    }

    [Fact]
    public void Image_rejects_blank_tags()
    {
        // Act
        var result = PublicMediaImageRuleTestData.Create(tags: ["catalog", " "]);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["Tags"].ShouldBe(["Tags cannot contain blank values."]);
    }

    [Theory]
    [InlineData(true, 0, "Tour links require a tour id and non-negative display order.")]
    [InlineData(false, -1, "Tour links require a tour id and non-negative display order.")]
    public void Image_requires_tour_links_with_a_tour_and_a_non_negative_position(bool emptyTourId, int displayOrder, string message)
    {
        // Arrange
        var link = new MediaImageTourLink(emptyTourId ? Guid.Empty : PublicMediaImageRuleTestData.TourId, displayOrder, false);

        // Act
        var result = PublicMediaImageRuleTestData.Create(tourLinks: [link]);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["TourLinks"].ShouldBe([message]);
    }

    [Fact]
    public void Image_cannot_be_linked_to_the_same_tour_twice()
    {
        // Arrange
        var first = new MediaImageTourLink(PublicMediaImageRuleTestData.TourId, 0, true);
        var second = new MediaImageTourLink(PublicMediaImageRuleTestData.TourId, 1, false);

        // Act
        var result = PublicMediaImageRuleTestData.Create(tourLinks: [first, second]);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["TourLinks"]
            .ShouldBe(["Tour links cannot contain duplicate tour ids."]);
    }

    [Theory]
    [InlineData(0, "image/jpeg")]
    [InlineData(-640, "image/jpeg")]
    [InlineData(640, " ")]
    public void Responsive_variant_lookup_finds_nothing_for_a_non_positive_width_or_blank_content_type(int width, string contentType)
    {
        // Arrange
        var image = PublicMediaImageRuleTestData.CreateLinked(0, true);

        // Act
        var variant = image.FindResponsiveVariant(width, contentType);

        // Assert
        variant.ShouldBeNull();
        image.FindResponsiveVariant(640, " IMAGE/JPEG ").ShouldNotBeNull().ObjectKey.ShouldBe("media/one-640.jpg");
    }

    [Fact]
    public void Gallery_order_puts_the_cover_first_and_then_follows_the_display_order()
    {
        // Arrange
        var third = PublicMediaImageRuleTestData.CreateLinked(2, false);
        var cover = PublicMediaImageRuleTestData.CreateLinked(5, true);
        var second = PublicMediaImageRuleTestData.CreateLinked(1, false);

        // Act
        var ordered = PublicMediaImage.OrderForGallery([third, cover, second]).ToArray();

        // Assert
        ordered.ShouldBe([cover, second, third]);
    }

    [Fact]
    public void Gallery_hides_a_translation_until_it_is_reviewed()
    {
        // Arrange
        var image = PublicMediaImageRuleTestData.CreateLinked(0, true);
        var drafted = image.SetDraftAccessibilityText(PublicContentCultures.PortugueseBrazil, "Ciclistas nas montanhas", null);

        // Act
        var beforeReview = image.GetGalleryAccessibility(PublicContentCultures.PortugueseBrazil);
        var reviewed = image.SetReviewedAccessibilityText(PublicContentCultures.PortugueseBrazil, "Ciclistas nas montanhas", null, false);
        var afterReview = image.GetGalleryAccessibility(PublicContentCultures.PortugueseBrazil);

        // Assert
        drafted.IsSuccess.ShouldBeTrue();
        reviewed.IsSuccess.ShouldBeTrue();
        beforeReview.ShouldBeNull();
        afterReview.ShouldNotBeNull().AltText.ShouldBe("Ciclistas nas montanhas");
    }

    [Fact]
    public void Draft_accessibility_text_without_alt_text_is_rejected_and_leaves_the_image_unchanged()
    {
        // Arrange
        var image = PublicMediaImageRuleTestData.CreateLinked(0, true);

        // Act
        var result = image.SetDraftAccessibilityText(PublicContentCultures.EnglishUnitedStates, " ", null);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["AltText"]
            .ShouldBe(["Alt text is required unless the image is decorative."]);
        image.AltText.ShouldBe("Cyclists in the mountains");
        image.RequiresHumanReview.ShouldBeFalse();
    }
}
