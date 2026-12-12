using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class PublicMediaImageTests
{
    [Fact]
    public void Finds_a_responsive_variant_by_width_and_content_type()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImageWithVariants(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            MediaImageProcessingStatus.Ready,
            [
                new MediaImageResponsiveVariant("media/image-640.avif", 640, 427, "image/avif", 640),
                new MediaImageResponsiveVariant("media/image-640.jpg", 640, 427, "image/jpeg", 640)
            ]);

        // Act
        var variant = image.FindResponsiveVariant(640, "image/jpeg");

        // Assert
        variant.ShouldNotBeNull();
        variant.ObjectKey.ShouldBe("media/image-640.jpg");
    }

    [Fact]
    public void Create_rejects_responsive_variants_with_duplicate_normalized_width_and_content_type()
    {
        // Arrange
        var metadata = new PublicMediaImageMetadata
        {
            Id = Guid.CreateVersion7(),
            SourceObjectKey = "media/source.jpg",
            Checksum = "sha256:abc",
            ContentType = "image/jpeg",
            FileSizeBytes = 2048,
            Dimensions = new MediaImageDimensions(1200, 800),
            ProcessingStatus = MediaImageProcessingStatus.Ready,
            AltText = "Cyclists in the mountains"
        };
        var variants = new[]
        {
            new MediaImageResponsiveVariant("media/image-640-a.jpg", 640, 427, "image/jpeg", 640),
            new MediaImageResponsiveVariant("media/image-640-b.jpg", 640, 427, "IMAGE/JPEG", 640)
        };
        var tourLinks = new[] { new MediaImageTourLink(Guid.CreateVersion7(), 0, true) };

        // Act
        var result = PublicMediaImage.Create(metadata, variants, ["mountain"], tourLinks);

        // Assert
        result.IsFailure.ShouldBeTrue();
        var validationErrors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        validationErrors.ContainsKey(nameof(PublicMediaImage.ResponsiveVariants)).ShouldBeTrue();
    }

    [Fact]
    public void Has_public_variants_requires_ready_status_and_responsive_variants()
    {
        // Arrange
        var readyImage = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);
        var pendingImage = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1024);

        // Act
        var readyResult = readyImage.HasPublicVariants;
        var pendingResult = pendingImage.HasPublicVariants;

        // Assert
        readyResult.ShouldBe(true);
        pendingResult.ShouldBe(false);
    }

    [Fact]
    public void Has_public_variants_for_processing_version_requires_matching_ready_variants()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateReadyImageForProcessingVersion(Guid.CreateVersion7(), 2);

        // Act
        var matchingVersionResult = image.HasPublicVariantsForProcessingVersion(2);
        var differentVersionResult = image.HasPublicVariantsForProcessingVersion(1);

        // Assert
        matchingVersionResult.ShouldBe(true);
        differentVersionResult.ShouldBe(false);
    }

    [Fact]
    public void Has_public_variants_for_processing_version_ignores_query_and_fragment_matches()
    {
        // Arrange
        var imageId = Guid.CreateVersion7();
        var image = PublicMediaImageTestFactory.CreateReadyImageWithVariantUri(
            imageId,
            new Uri($"https://cdn.example/media/{imageId:N}/v1/640-jpeg.jpg?next=/v2/#/v2/"));

        // Act
        var result = image.HasPublicVariantsForProcessingVersion(2);

        // Assert
        result.ShouldBe(false);
    }

    [Fact]
    public void Should_process_original_requires_missing_or_outdated_public_variants()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateReadyImageForProcessingVersion(Guid.CreateVersion7(), 2);
        var pendingImage = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1024);

        // Act
        var currentVersionResult = image.ShouldProcessOriginal(2);
        var outdatedVersionResult = image.ShouldProcessOriginal(3);
        var pendingResult = pendingImage.ShouldProcessOriginal(2);

        // Assert
        currentVersionResult.ShouldBe(false);
        outdatedVersionResult.ShouldBe(true);
        pendingResult.ShouldBe(true);
    }

    [Fact]
    public void Can_retain_public_variants_after_processing_failure_requires_existing_public_variants()
    {
        // Arrange
        var readyImage = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);
        var pendingImage = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1024);

        // Act
        var readyResult = readyImage.CanRetainPublicVariantsAfterProcessingFailure;
        var pendingResult = pendingImage.CanRetainPublicVariantsAfterProcessingFailure;

        // Assert
        readyResult.ShouldBe(true);
        pendingResult.ShouldBe(false);
    }

    [Fact]
    public void AI_generated_accessibility_text_requires_human_review_before_publication()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);

        // Act
        var result = image.SetAiDraftAccessibilityText(PublicContentCultures.EnglishUnitedStates, "Cyclists riding near a mountain trail", "Mountain cycling tour");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        image.RequiresHumanReview.ShouldBeTrue();
        image.IsAiGenerated.ShouldBeTrue();
        image.HasPublicVariants.ShouldBeFalse();
        var text = image.AccessibilityTexts.ShouldHaveSingleItem();
        text.RequiresHumanReview.ShouldBeTrue();
        text.IsAiGenerated.ShouldBeTrue();
    }

    [Fact]
    public void Reviewed_accessibility_text_allows_publication()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);
        image.SetAiDraftAccessibilityText(PublicContentCultures.EnglishUnitedStates, "Cyclists riding near a mountain trail", null).IsSuccess.ShouldBeTrue();

        // Act
        var result = image.SetReviewedAccessibilityText(PublicContentCultures.EnglishUnitedStates, "Cyclists riding near a mountain trail", null, isDecorative: false);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        image.RequiresHumanReview.ShouldBeFalse();
        image.IsAiGenerated.ShouldBeFalse();
        image.HasPublicVariants.ShouldBeTrue();
    }

    [Fact]
    public void Decorative_images_can_publish_without_alt_text_after_review()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);

        // Act
        var result = image.SetReviewedAccessibilityText(PublicContentCultures.EnglishUnitedStates, null, null, isDecorative: true);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        image.IsDecorative.ShouldBeTrue();
        image.AltText.ShouldBe(string.Empty);
        image.HasPublicVariants.ShouldBeTrue();
    }

    [Fact]
    public void Reviewed_non_decorative_images_require_alt_text()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);

        // Act
        var result = image.SetReviewedAccessibilityText(PublicContentCultures.EnglishUnitedStates, null, null, isDecorative: false);

        // Assert
        result.IsFailure.ShouldBeTrue();
        image.HasPublicVariants.ShouldBeTrue();
    }

    [Fact]
    public void AI_draft_accessibility_text_requires_alt_text()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);

        // Act
        var result = image.SetAiDraftAccessibilityText(PublicContentCultures.EnglishUnitedStates, string.Empty, null);

        // Assert
        result.IsFailure.ShouldBeTrue();
        image.HasPublicVariants.ShouldBeTrue();
    }

    [Fact]
    public void AI_draft_accessibility_text_cannot_mark_images_decorative()
    {
        // Arrange
        var language = PublicContentCultures.EnglishUnitedStates;

        // Act
        var result = PublicMediaImageAccessibilityText.Create(
            language,
            altText: null,
            caption: null,
            isDecorative: true,
            requiresHumanReview: true,
            isAiGenerated: true);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Accessibility_text_requires_language()
    {
        // Arrange
        ContentCulture? language = null;

        // Act
        var result = PublicMediaImageAccessibilityText.Create(
            language,
            altText: "Cyclists riding near a mountain trail",
            caption: null,
            isDecorative: false,
            requiresHumanReview: false,
            isAiGenerated: false);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Accessibility_text_rejects_unknown_language()
    {
        // Arrange
        var language = ContentCulture.Restore("fr-FR");

        // Act
        var result = PublicMediaImageAccessibilityText.Create(
            language,
            altText: "Cyclists riding near a mountain trail",
            caption: null,
            isDecorative: false,
            requiresHumanReview: false,
            isAiGenerated: false);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Decorative_accessibility_text_cannot_publish_alt_text()
    {
        // Arrange
        var language = PublicContentCultures.EnglishUnitedStates;

        // Act
        var result = PublicMediaImageAccessibilityText.CreateReviewed(
            language,
            altText: "Decorative flourish",
            caption: null,
            isDecorative: true);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void AI_generated_accessibility_text_cannot_skip_human_review()
    {
        // Arrange
        var language = PublicContentCultures.EnglishUnitedStates;

        // Act
        var result = PublicMediaImageAccessibilityText.Create(
            language,
            altText: "Cyclists riding near a mountain trail",
            caption: null,
            isDecorative: false,
            requiresHumanReview: false,
            isAiGenerated: true);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Accessibility_text_rejects_text_that_exceeds_contract_limits()
    {
        // Arrange
        var language = PublicContentCultures.EnglishUnitedStates;

        // Act
        var result = PublicMediaImageAccessibilityText.Create(
            language,
            altText: new string('a', Contracts.Application.ContractConstants.MaxAltTextLength + 1),
            caption: new string('c', Contracts.Application.ContractConstants.MaxCaptionLength + 1),
            isDecorative: false,
            requiresHumanReview: false,
            isAiGenerated: false);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Accessibility_text_publication_state_requires_reviewed_content()
    {
        // Arrange
        var reviewed = PublicMediaImageAccessibilityText.CreateReviewed(PublicContentCultures.EnglishUnitedStates, "Cyclists riding near a mountain trail", null, isDecorative: false);
        var decorative = PublicMediaImageAccessibilityText.CreateReviewed(PublicContentCultures.EnglishUnitedStates, null, null, isDecorative: true);
        var draft = PublicMediaImageAccessibilityText.Create(PublicContentCultures.EnglishUnitedStates, "Draft image", null, isDecorative: false, requiresHumanReview: true, isAiGenerated: false);

        // Act
        var reviewedResult = reviewed.Value.IsReviewedForPublication;
        var decorativeResult = decorative.Value.IsReviewedForPublication;
        var draftResult = draft.Value.IsReviewedForPublication;

        // Assert
        reviewedResult.ShouldBeTrue();
        decorativeResult.ShouldBeTrue();
        draftResult.ShouldBeFalse();
    }

    [Fact]
    public void Manual_draft_accessibility_text_requires_human_review_without_AI_flag()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);

        // Act
        var result = image.SetDraftAccessibilityText(PublicContentCultures.EnglishUnitedStates, "Editor draft image description", "Editor draft caption");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        image.RequiresHumanReview.ShouldBeTrue();
        image.IsAiGenerated.ShouldBeFalse();
        image.HasPublicVariants.ShouldBeFalse();
        var text = image.AccessibilityTexts.ShouldHaveSingleItem(accessibilityText => accessibilityText.Language == PublicContentCultures.EnglishUnitedStates);
        text.RequiresHumanReview.ShouldBeTrue();
        text.IsAiGenerated.ShouldBeFalse();
    }

    [Fact]
    public void Pt_br_AI_draft_does_not_replace_default_public_accessibility_text()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true, altText: "Reviewed default alt");

        // Act
        var result = image.SetAiDraftAccessibilityText(PublicContentCultures.PortugueseBrazil, "Rascunho em português", null);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        image.AltText.ShouldBe("Reviewed default alt");
        image.RequiresHumanReview.ShouldBeFalse();
        image.IsAiGenerated.ShouldBeFalse();
        image.HasPublicVariants.ShouldBeTrue();
    }

    [Fact]
    public void Accessibility_text_can_be_localized_independently_for_review()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);

        // Act
        var result = image.SetAiDraftAccessibilityText(PublicContentCultures.PortugueseBrazil, "Ciclistas em uma trilha de montanha", "Passeio de bicicleta");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        image.AccessibilityTexts.Count.ShouldBe(2);
        var localized = image.AccessibilityTexts.ShouldHaveSingleItem(text => text.Language == PublicContentCultures.PortugueseBrazil);
        localized.RequiresHumanReview.ShouldBeTrue();
        localized.IsAiGenerated.ShouldBeTrue();
    }

    [Fact]
    public void Gallery_placement_exposes_cover_and_display_order_for_current_view()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 3, true);

        // Act
        var isCover = image.IsCover;
        var displayOrder = image.DisplayOrder;

        // Assert
        isCover.ShouldBe(true);
        displayOrder.ShouldBe(3);
    }

    [Fact]
    public void Tour_placement_finds_cover_and_display_order_for_requested_tour()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var image = PublicMediaImageTestFactory.CreateImage(tourId, 2, false);

        // Act
        var belongsToTour = image.BelongsToTour(tourId);
        var missingTour = image.BelongsToTour(Guid.CreateVersion7());
        var isCover = image.IsCoverForTour(tourId);
        var displayOrder = image.GetDisplayOrderForTour(tourId);

        // Assert
        belongsToTour.ShouldBe(true);
        missingTour.ShouldBe(false);
        isCover.ShouldBe(false);
        displayOrder.ShouldBe(2);
    }

    [Fact]
    public void Tour_placement_returns_missing_outcome_for_unlinked_tour()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 2, false);
        var missingTourId = Guid.CreateVersion7();

        // Act
        var found = image.TryGetTourLink(missingTourId, out var link);
        var isCover = image.IsCoverForTour(missingTourId);
        var displayOrder = image.GetDisplayOrderForTour(missingTourId);

        // Assert
        found.ShouldBe(false);
        link.ShouldBeNull();
        isCover.ShouldBe(false);
        displayOrder.ShouldBe(int.MaxValue);
    }

    [Fact]
    public void Create_persists_sanitized_metadata_and_variant_text()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var imageId = Guid.CreateVersion7();
        var metadata = new PublicMediaImageMetadata
        {
            Id = imageId,
            SourceObjectKey = "media/source.jpg",
            Checksum = "  sha256:\u0001abc  ",
            ContentType = "  image/jpeg  ",
            FileSizeBytes = 2048,
            Dimensions = new MediaImageDimensions(1200, 800),
            ProcessingStatus = MediaImageProcessingStatus.Ready,
            AltText = "  Cyclists\u0002 in   mountains  ",
            Caption = "  Caption\u0003 text  ",
        };
        var variants = new[]
        {
            new MediaImageResponsiveVariant("  media/one-640.jpg  ", 640, 427, "  image/jpeg  ", 1024),
        };
        var tags = new[] { "  mountain  " };
        var tourLinks = new[] { new MediaImageTourLink(tourId, 0, true) };

        // Act
        var result = PublicMediaImage.Create(metadata, variants, tags, tourLinks);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var image = result.Value;
        image.Checksum.ShouldBe("sha256:abc");
        image.ContentType.ShouldBe("image/jpeg");
        image.AltText.ShouldBe("Cyclists in mountains");
        image.Caption.ShouldBe("Caption text");
        image.ResponsiveVariants[0].ContentType.ShouldBe("image/jpeg");
        image.Tags.ShouldContain("mountain");
    }

    [Fact]
    public void Create_rejects_ready_images_without_public_variants()
    {
        // Arrange
        var metadata = new PublicMediaImageMetadata
        {
            Id = Guid.CreateVersion7(),
            SourceObjectKey = "media/source.jpg",
            Checksum = "sha256:abc",
            ContentType = "image/jpeg",
            FileSizeBytes = 2048,
            Dimensions = new MediaImageDimensions(1200, 800),
            ProcessingStatus = MediaImageProcessingStatus.Ready,
            AltText = "Cyclists in the mountains",
        };
        var tourLinks = new[] { new MediaImageTourLink(Guid.CreateVersion7(), 0, true) };

        // Act
        var result = PublicMediaImage.Create(metadata, [], ["mountain"], tourLinks);

        // Assert
        result.IsFailure.ShouldBeTrue();
        var errorDetails = result.ErrorDetails ?? throw new InvalidOperationException("Expected validation error details.");
        var validationErrors = errorDetails.ValidationErrors ?? throw new InvalidOperationException("Expected validation errors.");
        validationErrors.ContainsKey(nameof(PublicMediaImage.ResponsiveVariants)).ShouldBe(true);
    }

    [Theory]
    [InlineData("/media/source.jpg")]
    [InlineData("media//source.jpg")]
    [InlineData("media/./source.jpg")]
    [InlineData("media/../source.jpg")]
    [InlineData("C:/media/source.jpg")]
    [InlineData("media\\source.jpg")]
    public void Create_rejects_invalid_source_object_keys(string sourceObjectKey)
    {
        // Arrange
        var metadata = new PublicMediaImageMetadata
        {
            Id = Guid.CreateVersion7(),
            SourceObjectKey = sourceObjectKey,
            Checksum = "sha256:abc",
            ContentType = "image/jpeg",
            FileSizeBytes = 2048,
            Dimensions = new MediaImageDimensions(1200, 800),
            ProcessingStatus = MediaImageProcessingStatus.Pending,
            AltText = "Cyclists in the mountains",
        };
        var tourLinks = new[] { new MediaImageTourLink(Guid.CreateVersion7(), 0, true) };

        // Act
        var result = PublicMediaImage.Create(metadata, [], ["mountain"], tourLinks);

        // Assert
        result.IsFailure.ShouldBeTrue();
        var validationErrors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        validationErrors.ContainsKey(nameof(PublicMediaImageMetadata.SourceObjectKey)).ShouldBeTrue();
    }

    [Fact]
    public void Create_rejects_source_object_keys_that_exceed_the_storage_limit()
    {
        // Arrange
        var metadata = new PublicMediaImageMetadata
        {
            Id = Guid.CreateVersion7(),
            SourceObjectKey = new string('a', 1025),
            Checksum = "sha256:abc",
            ContentType = "image/jpeg",
            FileSizeBytes = 2048,
            Dimensions = new MediaImageDimensions(1200, 800),
            ProcessingStatus = MediaImageProcessingStatus.Pending,
            AltText = "Cyclists in the mountains",
        };
        var tourLinks = new[] { new MediaImageTourLink(Guid.CreateVersion7(), 0, true) };

        // Act
        var result = PublicMediaImage.Create(metadata, [], ["mountain"], tourLinks);

        // Assert
        result.IsFailure.ShouldBeTrue();
        var validationErrors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        validationErrors.ContainsKey(nameof(PublicMediaImageMetadata.SourceObjectKey)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("/media/source.jpg")]
    [InlineData("media//source.jpg")]
    [InlineData("media/./source.jpg")]
    [InlineData("media/../source.jpg")]
    [InlineData("C:/media/source.jpg")]
    [InlineData("media\\source.jpg")]
    public void Create_rejects_invalid_responsive_variant_object_keys(string objectKey)
    {
        // Arrange
        var metadata = new PublicMediaImageMetadata
        {
            Id = Guid.CreateVersion7(),
            SourceObjectKey = "media/source.jpg",
            Checksum = "sha256:abc",
            ContentType = "image/jpeg",
            FileSizeBytes = 2048,
            Dimensions = new MediaImageDimensions(1200, 800),
            ProcessingStatus = MediaImageProcessingStatus.Ready,
            AltText = "Cyclists in the mountains",
        };
        var variants = new[] { new MediaImageResponsiveVariant(objectKey, 640, 427, "image/jpeg", 1024) };
        var tourLinks = new[] { new MediaImageTourLink(Guid.CreateVersion7(), 0, true) };

        // Act
        var result = PublicMediaImage.Create(metadata, variants, ["mountain"], tourLinks);

        // Assert
        result.IsFailure.ShouldBeTrue();
        var validationErrors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        validationErrors.ContainsKey(nameof(PublicMediaImage.ResponsiveVariants)).ShouldBeTrue();
    }

    [Fact]
    public void A_copy_keeps_the_whole_image_and_orders_its_placements()
    {
        // Arrange
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        var image = PublicMediaImageTestFactory.CreateGalleryImage([new MediaImageTourLink(second, 4, false), new MediaImageTourLink(first, 1, true)]);
        image.SetReviewedAccessibilityText(ContentCulture.Create("pt-BR").Value, "Ciclistas nas montanhas", null, isDecorative: false).IsSuccess.ShouldBeTrue();

        // Act
        var copy = image.Copy();

        // Assert
        copy.ShouldNotBeSameAs(image);
        copy.Id.ShouldBe(image.Id);
        copy.SourceObjectKey.ShouldBe(image.SourceObjectKey);
        copy.Checksum.ShouldBe(image.Checksum);
        copy.ContentType.ShouldBe(image.ContentType);
        copy.FileSizeBytes.ShouldBe(image.FileSizeBytes);
        copy.Dimensions.ShouldBe(image.Dimensions);
        copy.ProcessingStatus.ShouldBe(image.ProcessingStatus);
        copy.AltText.ShouldBe(image.AltText);
        copy.Caption.ShouldBe(image.Caption);
        copy.Tags.ShouldBe(image.Tags);
        copy.ResponsiveVariants.ShouldBe(image.ResponsiveVariants);
        copy.AccessibilityTexts.ShouldBe(image.AccessibilityTexts);
        copy.TourLinks.Select(link => link.CatalogTourId).ShouldBe([first, second]);
    }

    [Fact]
    public void Changing_a_copy_leaves_the_original_image_unchanged()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);
        var copy = image.Copy();

        // Act
        var draft = copy.SetDraftAccessibilityText(PublicContentCultures.Supported.Default, "New draft", null);

        // Assert
        draft.IsSuccess.ShouldBeTrue();
        copy.AltText.ShouldBe("New draft");
        image.AltText.ShouldBe("Cyclists in the mountains");
        image.RequiresHumanReview.ShouldBeFalse();
    }

    [Fact]
    public void A_copy_for_a_tour_keeps_only_that_tours_placement()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var placement = new MediaImageTourLink(tourId, 4, false);
        var image = PublicMediaImageTestFactory.CreateGalleryImage([new MediaImageTourLink(Guid.CreateVersion7(), 1, true), placement]);

        // Act
        var copy = image.CopyForTour(tourId);

        // Assert
        copy.Id.ShouldBe(image.Id);
        copy.TourLinks.ShouldHaveSingleItem().ShouldBe(placement);
        image.TourLinks.Count.ShouldBe(2);
    }

    [Fact]
    public void An_image_cannot_be_copied_for_a_tour_it_is_not_placed_in()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);

        // Act
        var copy = () => image.CopyForTour(Guid.CreateVersion7());

        // Assert
        copy.ShouldThrow<ArgumentException>();
    }
}
