using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class PublicMediaImageProcessingTransitionTests
{
    [Fact]
    public void Completing_processing_makes_the_image_ready_with_the_processed_output()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 2048);
        var variant = new MediaImageResponsiveVariant("media/processed/v1/640-jpeg.jpg", 640, 427, "image/jpeg", 1024);

        // Act
        var result = image.CompleteProcessing(new MediaImageDimensions(1200, 800), [variant]);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var completed = result.Value;
        completed.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Ready);
        completed.Dimensions.ShouldBe(new MediaImageDimensions(1200, 800));
        var completedVariant = completed.ResponsiveVariants.ShouldHaveSingleItem();
        completedVariant.ObjectKey.ShouldBe(variant.ObjectKey);
        completed.Id.ShouldBe(image.Id);
    }

    [Fact]
    public void Completing_processing_rejects_output_without_public_variants()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 2048);

        // Act
        var result = image.CompleteProcessing(new MediaImageDimensions(1200, 800), []);

        // Assert
        result.IsFailure.ShouldBeTrue();
        var validationErrors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        validationErrors.ContainsKey(nameof(PublicMediaImage.ResponsiveVariants)).ShouldBeTrue();
    }

    [Fact]
    public void Failing_processing_marks_the_image_failed_without_public_variants_and_keeps_its_dimensions()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 2048);

        // Act
        var result = image.FailProcessing();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var failed = result.Value;
        failed.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Failed);
        failed.ResponsiveVariants.Count.ShouldBe(0);
        failed.Dimensions.ShouldBe(image.Dimensions);
        failed.Id.ShouldBe(image.Id);
    }

    [Fact]
    public void Failing_processing_is_rejected_while_existing_public_variants_are_retained()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7());

        // Act
        var result = image.FailProcessing();

        // Assert
        result.IsFailure.ShouldBeTrue();
        var validationErrors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        validationErrors.ContainsKey(nameof(PublicMediaImage.ProcessingStatus)).ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_processing_result_keeps_the_text_of_every_language(bool processed)
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 2048);
        image.SetReviewedAccessibilityText(PublicContentCultures.EnglishUnitedStates, "A bay at dawn", "Dawn", isDecorative: false)
            .IsSuccess.ShouldBeTrue();
        image.SetAiDraftAccessibilityText(
            PublicContentCultures.PortugueseBrazil, "Uma baía ao amanhecer", "Amanhecer", new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero))
            .IsSuccess.ShouldBeTrue();
        var variant = new MediaImageResponsiveVariant("media/processed/v1/640-jpeg.jpg", 640, 427, "image/jpeg", 1024);

        // Act
        var result = processed ? image.CompleteProcessing(image.Dimensions, [variant]) : image.FailProcessing();

        // Assert
        result.Value.AccessibilityTexts.ShouldBe(image.AccessibilityTexts);
    }
}
