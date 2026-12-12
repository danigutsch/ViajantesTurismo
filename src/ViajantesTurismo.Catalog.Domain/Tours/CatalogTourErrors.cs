using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Domain.Tours;

/// <summary>
/// Provides expected business failures for Catalog tour presentation and publication.
/// </summary>
public static class CatalogTourErrors
{
    /// <summary>Indicates that another tour already has the public slug.</summary>
    /// <returns>A conflict result.</returns>
    public static Result SlugInUse() => Result.Conflict(
        detail: "The public tour slug is already in use.",
        code: "tour_slug_in_use");

    /// <summary>Indicates that another change of the tour was stored first.</summary>
    /// <param name="activity">What the caller was doing, as the subject of the sentence.</param>
    /// <returns>A conflict result with the code <see cref="ResultErrorCodes.ConcurrencyConflict"/>.</returns>
    public static Result ChangedDuring(string activity) => Result.Conflict(
        detail: $"The tour changed while {activity} was in progress. Reload it and try again.",
        code: ResultErrorCodes.ConcurrencyConflict);

    /// <summary>Indicates that another gallery placement was accepted after the caller read the gallery.</summary>
    /// <returns>A conflict result with the code <see cref="ResultErrorCodes.ConcurrencyConflict"/>.</returns>
    public static Result GalleryPlacementChanged() => Result.Conflict(
        detail: "Gallery placement changed. Read the current gallery before editing.",
        code: ResultErrorCodes.ConcurrencyConflict);

    /// <summary>Indicates that an accepted gallery placement is not applied yet.</summary>
    /// <returns>A conflict result.</returns>
    public static Result GalleryPlacementPending() => Result.Conflict(
        detail: "Accepted gallery placement is still pending.",
        code: "gallery_placement_pending");

    /// <summary>Indicates that the retired tour is retained for history and cannot be changed.</summary>
    /// <returns>A conflict result.</returns>
    public static Result Retired() => Result.Conflict(
        detail: "Retired tours cannot be edited or published.",
        code: "tour_retired");

    /// <summary>
    /// Indicates that a published tour must be unpublished before its presentation can change.
    /// </summary>
    /// <returns>A conflict result.</returns>
    public static Result PublishedPresentationChange() => Result.Conflict(
        detail: "Published tours must be unpublished before their presentation can change.",
        code: "tour_published");

    /// <summary>
    /// Indicates that a tour lacks the public content required for publication.
    /// </summary>
    /// <returns>A validation result.</returns>
    public static Result PublicationNotReady() => Result.Invalid(
        detail: "Catalog tours require a title, summary, and slug before publication.",
        field: nameof(CatalogTour.Summary),
        message: "Catalog tours require a title, summary, and slug before publication.");

    /// <summary>
    /// Indicates that one or more presentation values are invalid.
    /// </summary>
    /// <param name="errors">The field validation messages.</param>
    /// <returns>A validation result.</returns>
    public static Result<CatalogTourPresentation> InvalidPresentation(IReadOnlyDictionary<string, string[]> errors) =>
        Result.Invalid<CatalogTourPresentation>("Catalog tour presentation is invalid.", errors);

    /// <summary>
    /// Gets the field message for a missing title.
    /// </summary>
    /// <returns>The validation message.</returns>
    public static string TitleRequired() => "Title is required.";

    /// <summary>
    /// Gets the field message for a slug that cannot form a safe public path segment.
    /// </summary>
    /// <returns>The validation message.</returns>
    public static string UnsafeSlug() => "Slug must be a safe URL path segment.";

    /// <summary>
    /// Gets the field message for text that exceeds its maximum length.
    /// </summary>
    /// <param name="field">The invalid field.</param>
    /// <param name="maxLength">The maximum allowed length.</param>
    /// <returns>The validation message.</returns>
    public static string TextTooLong(string field, int maxLength) => $"{field} cannot exceed {maxLength} characters.";
}
