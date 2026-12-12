using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.InputNormalization;
using SharedKernel.ObjectStorage;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Domain.Media;

/// <summary>
/// Public metadata for a media image used by Catalog tours.
/// </summary>
public sealed class PublicMediaImage
{
    private readonly List<MediaImageResponsiveVariant> _responsiveVariants = [];
    private readonly List<MediaImageTourLink> _tourLinks = [];
    private readonly List<string> _tags = [];
    private readonly List<PublicMediaImageAccessibilityText> _accessibilityTexts = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="PublicMediaImage"/> class.
    /// </summary>
    /// <param name="metadata">The scalar media image metadata.</param>
    /// <param name="responsiveVariants">The public responsive renditions.</param>
    /// <param name="tags">The editorial tags for discovery and grouping.</param>
    /// <param name="tourLinks">The tour gallery placements.</param>
    /// <param name="accessibilityTexts">Optional localized accessibility text review states.</param>
    private PublicMediaImage(
        PublicMediaImageMetadata metadata,
        IReadOnlyList<MediaImageResponsiveVariant> responsiveVariants,
        IReadOnlyList<string> tags,
        IReadOnlyList<MediaImageTourLink> tourLinks,
        IReadOnlyList<PublicMediaImageAccessibilityText>? accessibilityTexts = null)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(responsiveVariants);
        ArgumentNullException.ThrowIfNull(tags);
        ArgumentNullException.ThrowIfNull(tourLinks);

        Id = metadata.Id;
        SourceObjectKey = metadata.SourceObjectKey;
        Checksum = metadata.Checksum;
        ContentType = metadata.ContentType;
        FileSizeBytes = metadata.FileSizeBytes;
        Dimensions = metadata.Dimensions;
        ProcessingStatus = metadata.ProcessingStatus;
        _responsiveVariants = [.. responsiveVariants.Select((variant, index) => variant with { SortOrder = index })];
        _tags.AddRange(tags);
        _tourLinks = [.. tourLinks];
        AltText = metadata.AltText;
        Caption = metadata.Caption;
        IsDecorative = metadata.IsDecorative;
        RequiresHumanReview = metadata.RequiresHumanReview;
        IsAiGenerated = metadata.IsAiGenerated;
        _accessibilityTexts.AddRange(accessibilityTexts is { Count: > 0 }
            ? accessibilityTexts
            : CreateDefaultAccessibilityText(metadata));
    }

    private PublicMediaImage()
    {
        SourceObjectKey = string.Empty;
        Checksum = string.Empty;
        ContentType = string.Empty;
        Dimensions = null!;
        AltText = string.Empty;
    }

    /// <summary>
    /// Gets the stable media image identifier.
    /// </summary>
    public Guid Id
    {
        get; private set;
    }

    /// <summary>
    /// Gets the version of the stored image, which each save increases, or zero for an image that was never stored.
    /// </summary>
    public long Version
    {
        get; private set;
    }

    /// <summary>
    /// Gets the original source object key.
    /// </summary>
    public string SourceObjectKey
    {
        get; private set;
    }

    /// <summary>
    /// Gets the content checksum supplied by the media source.
    /// </summary>
    public string Checksum
    {
        get; private set;
    }

    /// <summary>
    /// Gets the source media content type.
    /// </summary>
    public string ContentType
    {
        get; private set;
    }

    /// <summary>
    /// Gets the source file size in bytes.
    /// </summary>
    public long FileSizeBytes
    {
        get; private set;
    }

    /// <summary>
    /// Gets the source image dimensions.
    /// </summary>
    public MediaImageDimensions Dimensions
    {
        get; private set;
    }

    /// <summary>
    /// Gets the external processing state.
    /// </summary>
    public MediaImageProcessingStatus ProcessingStatus
    {
        get; private set;
    }

    /// <summary>
    /// Gets the public responsive renditions.
    /// </summary>
    public IReadOnlyList<MediaImageResponsiveVariant> ResponsiveVariants => _responsiveVariants.AsReadOnly();

    /// <summary>
    /// Gets the editorial tags for discovery and grouping.
    /// </summary>
    public IReadOnlyList<string> Tags => _tags.AsReadOnly();

    /// <summary>
    /// Gets the tour gallery placements.
    /// </summary>
    public IReadOnlyList<MediaImageTourLink> TourLinks => _tourLinks.AsReadOnly();

    /// <summary>
    /// Gets the accessible image description.
    /// </summary>
    public string AltText
    {
        get; private set;
    }

    /// <summary>
    /// Gets the optional public caption.
    /// </summary>
    public string? Caption
    {
        get; private set;
    }

    /// <summary>
    /// Gets a value indicating whether the image is intentionally decorative.
    /// </summary>
    public bool IsDecorative
    {
        get; private set;
    }

    /// <summary>
    /// Gets a value indicating whether accessibility text needs human review before publication.
    /// </summary>
    public bool RequiresHumanReview
    {
        get; private set;
    }

    /// <summary>
    /// Gets a value indicating whether the current accessibility text is an AI-assisted draft.
    /// </summary>
    public bool IsAiGenerated
    {
        get; private set;
    }

    /// <summary>
    /// Gets localized accessibility text for this image.
    /// </summary>
    public IReadOnlyList<PublicMediaImageAccessibilityText> AccessibilityTexts => _accessibilityTexts.AsReadOnly();

    /// <summary>
    /// Gets the image display order within its current tour gallery view.
    /// </summary>
    public int DisplayOrder => _tourLinks.Count == 0 ? 0 : _tourLinks.Min(link => link.DisplayOrder);

    /// <summary>
    /// Gets a value indicating whether the image is a cover image in its current tour gallery view.
    /// </summary>
    public bool IsCover => _tourLinks.Any(link => link.IsCover);

    /// <summary>
    /// Gets a value indicating whether the image has public variants that can be shown in the catalog.
    /// </summary>
    public bool HasPublicVariants => ProcessingStatus == MediaImageProcessingStatus.Ready && _responsiveVariants.Count > 0 && HasReviewedAccessibilityText;

    /// <summary>
    /// Gets a value indicating whether this image has reviewed public accessibility text.
    /// </summary>
    public bool HasReviewedAccessibilityText => !RequiresHumanReview && (IsDecorative || !string.IsNullOrWhiteSpace(AltText));

    /// <summary>Gets reviewed gallery text in the requested culture, using the default when no translation exists.</summary>
    /// <remarks>A pending translation makes the photo unavailable in its culture until review is complete.</remarks>
    public PublicMediaImageAccessibilityText? GetGalleryAccessibility(ContentCulture culture)
    {
        if (!HasPublicVariants)
        {
            return null;
        }

        var defaultCulture = PublicContentCultures.Supported.Default;
        if (culture != defaultCulture && _accessibilityTexts.Find(text => text.Language == culture) is { } translated)
        {
            return translated.IsReviewedForPublication ? translated : null;
        }

        return PublicMediaImageAccessibilityText.Create(defaultCulture, AltText, Caption, IsDecorative, RequiresHumanReview, IsAiGenerated).Value;
    }

    /// <summary>
    /// Finds a processed rendition by its width and media content type.
    /// </summary>
    /// <param name="width">The rendition width in pixels.</param>
    /// <param name="contentType">The rendition media content type.</param>
    /// <returns>The matching rendition, or <see langword="null"/> when no rendition matches.</returns>
    public MediaImageResponsiveVariant? FindResponsiveVariant(int width, string contentType)
    {
        if (width <= 0 || string.IsNullOrWhiteSpace(contentType))
        {
            return null;
        }

        return _responsiveVariants.FirstOrDefault(variant =>
            variant.Width == width && string.Equals(variant.ContentType, contentType.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Creates a public media image after validating catalog media rules.
    /// </summary>
    /// <param name="metadata">The scalar media image metadata.</param>
    /// <param name="responsiveVariants">The public responsive renditions.</param>
    /// <param name="tags">The editorial tags for discovery and grouping.</param>
    /// <param name="tourLinks">The tour gallery placements.</param>
    /// <returns>A result containing the media image when valid.</returns>
    public static Result<PublicMediaImage> Create(
        PublicMediaImageMetadata metadata,
        IReadOnlyList<MediaImageResponsiveVariant> responsiveVariants,
        IReadOnlyList<string> tags,
        IReadOnlyList<MediaImageTourLink> tourLinks)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(responsiveVariants);
        ArgumentNullException.ThrowIfNull(tags);
        ArgumentNullException.ThrowIfNull(tourLinks);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (IsInvalidObjectKey(metadata.SourceObjectKey))
        {
            errors[nameof(PublicMediaImageMetadata.SourceObjectKey)] = ["Source object key must be a relative path without empty or dot segments."];
        }

        ValidateAccessibilityText(errors, metadata);
        ValidateRequiredText(errors, nameof(PublicMediaImageMetadata.Checksum), metadata.Checksum, CatalogDomainLimits.MaxChecksumLength, "Checksum is required.", nameof(PublicMediaImageMetadata.Checksum));
        ValidateRequiredText(errors, nameof(PublicMediaImageMetadata.ContentType), metadata.ContentType, CatalogDomainLimits.MaxContentTypeLength, "ContentType is required.", nameof(PublicMediaImageMetadata.ContentType));
        ValidateOptionalText(errors, nameof(PublicMediaImageMetadata.Caption), metadata.Caption, CatalogDomainLimits.MaxCaptionLength, nameof(PublicMediaImageMetadata.Caption));

        if (metadata.FileSizeBytes <= 0)
        {
            errors[nameof(PublicMediaImageMetadata.FileSizeBytes)] = ["File size must be positive."];
        }

        if (metadata.Dimensions.Width <= 0 || metadata.Dimensions.Height <= 0)
        {
            errors[nameof(PublicMediaImageMetadata.Dimensions)] = ["Dimensions must be positive."];
        }

        if (metadata.ProcessingStatus == MediaImageProcessingStatus.None || !Enum.IsDefined(metadata.ProcessingStatus))
        {
            errors[nameof(PublicMediaImageMetadata.ProcessingStatus)] = ["Processing status is required."];
        }

        ValidateTourLinks(errors, tourLinks);
        ValidateResponsiveVariants(errors, responsiveVariants, metadata.ProcessingStatus);

        if (tags.Any(tag => string.IsNullOrWhiteSpace(StringSanitizer.Sanitize(tag))))
        {
            errors[nameof(Tags)] = ["Tags cannot contain blank values."];
        }

        return errors.Count > 0
            ? Result.Invalid<PublicMediaImage>("Public media image is invalid.", errors)
            : Result.Ok(new PublicMediaImage(SanitizeMetadata(metadata), SanitizeResponsiveVariants(responsiveVariants), StringSanitizer.SanitizeCollection(tags), tourLinks));
    }

    /// <summary>
    /// Returns an independent copy with sanitized text, renditions in sort order, and placements in display order.
    /// </summary>
    /// <returns>The copied image.</returns>
    public PublicMediaImage Copy() => CopyWith(_tourLinks);

    /// <summary>
    /// Returns an independent copy that keeps only the placement in one tour's gallery.
    /// </summary>
    /// <param name="catalogTourId">The Catalog tour identifier.</param>
    /// <returns>The copied image.</returns>
    /// <exception cref="ArgumentException">The image is not placed in the tour's gallery.</exception>
    public PublicMediaImage CopyForTour(Guid catalogTourId)
    {
        if (!TryGetTourLink(catalogTourId, out var link))
        {
            throw new ArgumentException("The image is not placed in the tour's gallery.", nameof(catalogTourId));
        }

        return CopyWith([link]);
    }

    /// <summary>
    /// Returns an independent copy with the version that the next save stores.
    /// </summary>
    /// <returns>The copied image.</returns>
    public PublicMediaImage NextVersion()
    {
        var next = Copy();
        next.Version = checked(Version + 1);
        return next;
    }

    /// <summary>
    /// Returns whether this image belongs to a Catalog tour.
    /// </summary>
    /// <param name="catalogTourId">The Catalog tour identifier.</param>
    /// <returns><see langword="true" /> when this image is linked to the tour.</returns>
    public bool BelongsToTour(Guid catalogTourId)
    {
        return _tourLinks.Any(link => link.CatalogTourId == catalogTourId);
    }

    /// <summary>
    /// Returns whether this image is the cover image for a Catalog tour.
    /// </summary>
    /// <param name="catalogTourId">The Catalog tour identifier.</param>
    /// <returns><see langword="true" /> when the tour link marks this image as the cover.</returns>
    public bool IsCoverForTour(Guid catalogTourId)
    {
        return TryGetTourLink(catalogTourId, out var link) && link.IsCover;
    }

    /// <summary>
    /// Returns the display order for a Catalog tour.
    /// </summary>
    /// <param name="catalogTourId">The Catalog tour identifier.</param>
    /// <returns>The image display order for the tour gallery.</returns>
    public int GetDisplayOrderForTour(Guid catalogTourId)
    {
        return TryGetTourLink(catalogTourId, out var link) ? link.DisplayOrder : int.MaxValue;
    }

    /// <summary>
    /// Attempts to get this image's placement for a Catalog tour.
    /// </summary>
    /// <param name="catalogTourId">The Catalog tour identifier.</param>
    /// <param name="link">The tour placement when linked.</param>
    /// <returns><see langword="true" /> when a placement exists for the requested tour.</returns>
    public bool TryGetTourLink(Guid catalogTourId, [NotNullWhen(true)] out MediaImageTourLink? link)
    {
        link = _tourLinks.FirstOrDefault(tourLink => tourLink.CatalogTourId == catalogTourId);

        return link is not null;
    }

    /// <summary>
    /// Gets a value indicating whether existing public variants should remain visible after processing fails.
    /// </summary>
    public bool CanRetainPublicVariantsAfterProcessingFailure => HasPublicVariants;

    /// <summary>
    /// Returns whether the image already has public variants for a processing version.
    /// </summary>
    /// <param name="processingVersion">The deterministic processing output version.</param>
    /// <returns><see langword="true" /> when all public variants belong to the requested version.</returns>
    public bool HasPublicVariantsForProcessingVersion(int processingVersion)
    {
        var versionSegment = string.Create(CultureInfo.InvariantCulture, $"/v{processingVersion}/");

        return HasPublicVariants
            && _responsiveVariants.All(variant => variant.ObjectKey.Contains(versionSegment, StringComparison.Ordinal));
    }

    /// <summary>
    /// Returns whether the original image should be processed for the requested deterministic output version.
    /// </summary>
    /// <param name="processingVersion">The deterministic processing output version.</param>
    /// <returns><see langword="true" /> when processing is needed for the requested version.</returns>
    public bool ShouldProcessOriginal(int processingVersion)
    {
        return !HasPublicVariantsForProcessingVersion(processingVersion);
    }

    /// <summary>
    /// Completes processing of the original image, making the processed public variants ready for catalog use.
    /// </summary>
    /// <param name="dimensions">The processed image dimensions.</param>
    /// <param name="variants">The processed public variants.</param>
    /// <returns>A result containing the ready media image when the processed output is valid.</returns>
    public Result<PublicMediaImage> CompleteProcessing(
        MediaImageDimensions dimensions,
        IReadOnlyList<MediaImageResponsiveVariant> variants)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(variants);

        return WithProcessingResult(dimensions, MediaImageProcessingStatus.Ready, variants);
    }

    /// <summary>
    /// Records that processing of the original image failed, leaving the image without public variants.
    /// </summary>
    /// <returns>
    /// A result containing the failed media image, or a failure when existing public variants must be retained instead.
    /// </returns>
    public Result<PublicMediaImage> FailProcessing()
    {
        if (CanRetainPublicVariantsAfterProcessingFailure)
        {
            return Result.Invalid<PublicMediaImage>(
                "Public media image is invalid.",
                new Dictionary<string, string[]>(StringComparer.Ordinal)
                {
                    [nameof(ProcessingStatus)] = ["Images with public variants retain them when processing fails."],
                });
        }

        return WithProcessingResult(Dimensions, MediaImageProcessingStatus.Failed, []);
    }

    private Result<PublicMediaImage> WithProcessingResult(
        MediaImageDimensions dimensions,
        MediaImageProcessingStatus status,
        IReadOnlyList<MediaImageResponsiveVariant> variants)
    {
        var processed = Create(DescribeMetadata(dimensions, status), variants, Tags, TourLinks);
        if (processed.IsSuccess)
        {
            processed.Value.Version = Version;
            processed.Value._accessibilityTexts.Clear();
            processed.Value._accessibilityTexts.AddRange(_accessibilityTexts);
        }

        return processed;
    }

    private PublicMediaImage CopyWith(IEnumerable<MediaImageTourLink> tourLinks) => new(
        SanitizeMetadata(DescribeMetadata(Dimensions, ProcessingStatus)),
        [.. _responsiveVariants.OrderBy(variant => variant.SortOrder)],
        StringSanitizer.SanitizeCollection(_tags),
        [.. tourLinks.OrderBy(link => link.DisplayOrder)],
        _accessibilityTexts)
    {
        Version = Version
    };

    private PublicMediaImageMetadata DescribeMetadata(MediaImageDimensions dimensions, MediaImageProcessingStatus status) => new()
    {
        Id = Id,
        SourceObjectKey = SourceObjectKey,
        Checksum = Checksum,
        ContentType = ContentType,
        FileSizeBytes = FileSizeBytes,
        Dimensions = dimensions,
        ProcessingStatus = status,
        AltText = AltText,
        Caption = Caption,
        IsDecorative = IsDecorative,
        RequiresHumanReview = RequiresHumanReview,
        IsAiGenerated = IsAiGenerated,
    };

    /// <summary>
    /// Adds or replaces AI-assisted draft accessibility text for a language.
    /// </summary>
    /// <param name="language">The text language.</param>
    /// <param name="altText">The drafted accessible image description.</param>
    /// <param name="caption">The optional drafted caption.</param>
    /// <param name="pendingDraftCreatedAt">The current draft creation time when known.</param>
    /// <returns>A result indicating whether the draft was accepted.</returns>
    public Result SetAiDraftAccessibilityText(ContentCulture? language, string altText, string? caption, DateTimeOffset? pendingDraftCreatedAt = null)
    {
        var result = PublicMediaImageAccessibilityText.CreateAiDraft(language, altText, caption, pendingDraftCreatedAt);
        if (result.IsFailure)
        {
            return Result.Invalid(result.ErrorDetails.Detail, ToValidationDictionary(result.ErrorDetails.ValidationErrors));
        }

        ReplaceAccessibilityText(result.Value);
        if (language == PublicContentCultures.Supported.Default)
        {
            AltText = result.Value.AltText ?? string.Empty;
            Caption = result.Value.Caption;
            IsDecorative = result.Value.IsDecorative;
            RequiresHumanReview = true;
            IsAiGenerated = true;
        }

        return Result.Ok();
    }

    /// <summary>
    /// Adds or replaces editor-entered draft accessibility text for a language.
    /// </summary>
    /// <param name="language">The text language.</param>
    /// <param name="altText">The drafted accessible image description.</param>
    /// <param name="caption">The optional drafted caption.</param>
    /// <returns>A result indicating whether the draft was accepted.</returns>
    public Result SetDraftAccessibilityText(ContentCulture? language, string altText, string? caption)
    {
        var result = PublicMediaImageAccessibilityText.Create(language, altText, caption, isDecorative: false, requiresHumanReview: true, isAiGenerated: false);
        if (result.IsFailure)
        {
            return Result.Invalid(result.ErrorDetails.Detail, ToValidationDictionary(result.ErrorDetails.ValidationErrors));
        }

        ReplaceAccessibilityText(result.Value);
        if (language == PublicContentCultures.Supported.Default)
        {
            AltText = result.Value.AltText ?? string.Empty;
            Caption = result.Value.Caption;
            IsDecorative = result.Value.IsDecorative;
            RequiresHumanReview = true;
            IsAiGenerated = false;
        }

        return Result.Ok();
    }

    /// <summary>
    /// Adds or replaces editor-reviewed accessibility text for a language.
    /// </summary>
    /// <param name="language">The text language.</param>
    /// <param name="altText">The approved accessible image description.</param>
    /// <param name="caption">The optional approved caption.</param>
    /// <param name="isDecorative">Whether the image is intentionally decorative.</param>
    /// <returns>A result indicating whether the reviewed text was accepted.</returns>
    public Result SetReviewedAccessibilityText(ContentCulture? language, string? altText, string? caption, bool isDecorative)
    {
        var result = PublicMediaImageAccessibilityText.CreateReviewed(language, altText, caption, isDecorative);
        if (result.IsFailure)
        {
            return Result.Invalid(result.ErrorDetails.Detail, ToValidationDictionary(result.ErrorDetails.ValidationErrors));
        }

        ReplaceAccessibilityText(result.Value);
        if (language == PublicContentCultures.Supported.Default)
        {
            AltText = result.Value.AltText ?? string.Empty;
            Caption = result.Value.Caption;
            IsDecorative = result.Value.IsDecorative;
            RequiresHumanReview = false;
            IsAiGenerated = false;
        }

        return Result.Ok();
    }

    private static PublicMediaImageMetadata SanitizeMetadata(PublicMediaImageMetadata metadata)
    {
        return new PublicMediaImageMetadata
        {
            Id = metadata.Id,
            SourceObjectKey = StringSanitizer.Sanitize(metadata.SourceObjectKey) ?? string.Empty,
            Checksum = StringSanitizer.Sanitize(metadata.Checksum),
            ContentType = StringSanitizer.Sanitize(metadata.ContentType),
            FileSizeBytes = metadata.FileSizeBytes,
            Dimensions = metadata.Dimensions,
            ProcessingStatus = metadata.ProcessingStatus,
            AltText = StringSanitizer.Sanitize(metadata.AltText),
            Caption = StringSanitizer.Sanitize(metadata.Caption),
            IsDecorative = metadata.IsDecorative,
            RequiresHumanReview = metadata.RequiresHumanReview,
            IsAiGenerated = metadata.IsAiGenerated,
        };
    }

    private static MediaImageResponsiveVariant[] SanitizeResponsiveVariants(IEnumerable<MediaImageResponsiveVariant> variants)
    {
        return [.. variants.Select(static variant => variant with
        {
            ObjectKey = StringSanitizer.Sanitize(variant.ObjectKey) ?? string.Empty,
            ContentType = StringSanitizer.Sanitize(variant.ContentType)
        })];
    }

    private static void ValidateTourLinks(Dictionary<string, string[]> errors, IReadOnlyCollection<MediaImageTourLink> tourLinks)
    {
        if (tourLinks.Count == 0)
        {
            errors[nameof(TourLinks)] = ["At least one tour link is required."];
        }
        else if (tourLinks.Any(link => link.CatalogTourId == Guid.Empty || link.DisplayOrder < 0))
        {
            errors[nameof(TourLinks)] = ["Tour links require a tour id and non-negative display order."];
        }
        else if (tourLinks.Select(link => link.CatalogTourId).Distinct().Count() != tourLinks.Count)
        {
            errors[nameof(TourLinks)] = ["Tour links cannot contain duplicate tour ids."];
        }
    }

    private void ReplaceAccessibilityText(PublicMediaImageAccessibilityText text)
    {
        _accessibilityTexts.RemoveAll(item => item.Language == text.Language);
        _accessibilityTexts.Add(text);
    }

    private static IReadOnlyList<PublicMediaImageAccessibilityText> CreateDefaultAccessibilityText(PublicMediaImageMetadata metadata)
    {
        var result = PublicMediaImageAccessibilityText.Create(
            PublicContentCultures.Supported.Default,
            metadata.AltText,
            metadata.Caption,
            metadata.IsDecorative,
            metadata.RequiresHumanReview,
            metadata.IsAiGenerated);

        return result.IsSuccess ? [result.Value] : [];
    }

    private static void ValidateAccessibilityText(Dictionary<string, string[]> errors, PublicMediaImageMetadata metadata)
    {
        var result = PublicMediaImageAccessibilityText.Create(
            PublicContentCultures.Supported.Default,
            metadata.AltText,
            metadata.Caption,
            metadata.IsDecorative,
            metadata.RequiresHumanReview,
            metadata.IsAiGenerated);

        if (result.IsFailure && result.ErrorDetails?.ValidationErrors is not null)
        {
            foreach (var error in result.ErrorDetails.ValidationErrors)
            {
                errors[error.Key] = [.. error.Value];
            }
        }
    }

    private static Dictionary<string, string[]> ToValidationDictionary(IReadOnlyDictionary<string, IReadOnlyList<string>>? validationErrors)
    {
        return validationErrors?.ToDictionary(error => error.Key, error => error.Value.ToArray(), StringComparer.Ordinal)
            ?? new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                [nameof(AccessibilityTexts)] = ["Accessibility text is invalid."]
            };
    }

    private static void ValidateResponsiveVariants(
        Dictionary<string, string[]> errors,
        IReadOnlyCollection<MediaImageResponsiveVariant> responsiveVariants,
        MediaImageProcessingStatus processingStatus)
    {
        if (responsiveVariants.Any(IsInvalidResponsiveVariant))
        {
            errors[nameof(ResponsiveVariants)] = ["Responsive variants must include valid relative object keys, positive dimensions, content type, and file size."];
        }
        else if (responsiveVariants
            .GroupBy(static variant => (variant.Width, ContentType: StringSanitizer.Sanitize(variant.ContentType).ToUpperInvariant()))
            .Any(static group => group.Count() > 1))
        {
            errors[nameof(ResponsiveVariants)] = ["Responsive variants cannot duplicate a width and content type."];
        }
        else if (processingStatus == MediaImageProcessingStatus.Ready && responsiveVariants.Count == 0)
        {
            errors[nameof(ResponsiveVariants)] = ["Ready images require at least one processed public variant."];
        }
    }

    private static bool IsInvalidResponsiveVariant(MediaImageResponsiveVariant variant)
    {
        var contentType = StringSanitizer.Sanitize(variant.ContentType);

        return IsInvalidObjectKey(variant.ObjectKey)
            || variant.Width <= 0
            || variant.Height <= 0
            || string.IsNullOrWhiteSpace(contentType)
            || contentType.Length > CatalogDomainLimits.MaxContentTypeLength
            || variant.FileSizeBytes <= 0;
    }

    private static bool IsInvalidObjectKey(string? objectKey)
    {
        var sanitized = StringSanitizer.Sanitize(objectKey);
        return !ObjectStorageKey.TryFrom(sanitized, out _, CatalogDomainLimits.MaxMediaObjectKeyLength);
    }

    private static void ValidateRequiredText(
        Dictionary<string, string[]> errors,
        string field,
        string value,
        int maxLength,
        string requiredMessage,
        string displayName)
    {
        var sanitized = StringSanitizer.Sanitize(value);
        if (string.IsNullOrWhiteSpace(sanitized))
        {
            errors[field] = [requiredMessage];
        }
        else if (sanitized.Length > maxLength)
        {
            errors[field] = [$"{displayName} cannot exceed {maxLength} characters."];
        }
    }

    private static void ValidateOptionalText(
        Dictionary<string, string[]> errors,
        string field,
        string? value,
        int maxLength,
        string displayName)
    {
        var sanitized = StringSanitizer.Sanitize(value);
        if (sanitized?.Length > maxLength)
        {
            errors[field] = [$"{displayName} cannot exceed {maxLength} characters."];
        }
    }
}
