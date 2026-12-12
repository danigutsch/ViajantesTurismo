using SharedKernel.BuildingBlocks;
using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Domain.PublicContent;

/// <summary>
/// Provides validation errors for editable public website content.
/// </summary>
public static class PublicContentErrors
{
    /// <summary>Indicates that the caller sent an empty content identifier.</summary>
    /// <returns>A validation result.</returns>
    public static Result EmptyId() => Result.Invalid(
        detail: "Public content identifier must not be empty.",
        field: "id",
        message: "Id is required.");

    /// <summary>Indicates that another content entry already owns the key.</summary>
    /// <returns>A conflict result.</returns>
    public static Result KeyAlreadyUsed() => Result.Conflict(
        detail: "Another public content entry already uses this key. Open that entry to change it.",
        code: "content_key_in_use");

    /// <summary>Indicates that the entry with this identifier is stored under another key.</summary>
    /// <returns>A conflict result.</returns>
    public static Result KeyCannotChange() => Result.Conflict(
        detail: "A public content entry keeps its key. Create a new entry for another key.",
        code: "content_key_cannot_change");

    /// <summary>Indicates that a save of a stored entry does not name the version it is based on.</summary>
    /// <returns>A conflict result.</returns>
    public static Result VersionRequired() => Result.Conflict(
        detail: "This public content entry is already stored. Load it before you change it.",
        code: "precondition_required");

    /// <summary>Indicates that the entry is no longer the version that the save is based on.</summary>
    /// <returns>A conflict result with the code <see cref="ResultErrorCodes.ConcurrencyConflict"/>.</returns>
    public static Result ChangedSinceRead() => Result.Conflict(
        detail: "This public content entry was changed after it was loaded. Load it again before you change it.",
        code: ResultErrorCodes.ConcurrencyConflict);

    /// <summary>
    /// Indicates that a content key is missing.
    /// </summary>
    /// <returns>A validation result.</returns>
    public static Result EmptyKey() => Result.Invalid(
        detail: "Public content key cannot be empty or whitespace.",
        field: "key",
        message: "Key is required.");

    /// <summary>Indicates that a content key contains Unicode text that cannot be normalized.</summary>
    /// <returns>A key validation result without the submitted text.</returns>
    public static Result InvalidKeyUnicode() => Result.Invalid(
        detail: "Public content key must contain valid Unicode text.",
        field: "key",
        message: "Key must contain valid Unicode text.");

    /// <summary>
    /// Indicates that a content key is too long.
    /// </summary>
    /// <param name="maxLength">The maximum allowed length.</param>
    /// <param name="actualLength">The actual length.</param>
    /// <returns>A validation result.</returns>
    public static Result KeyTooLong(int maxLength, int actualLength) => Result.Invalid(
        detail: $"Public content key cannot exceed {maxLength} characters. Received: {actualLength} characters.",
        field: "key",
        message: $"Key cannot exceed {maxLength} characters.");

    /// <summary>
    /// Indicates that a selected language is not supported.
    /// </summary>
    /// <param name="field">The invalid field.</param>
    /// <returns>A validation result.</returns>
    public static Result UnsupportedLanguage(string field) => Result.Invalid(
        detail: $"Public content {field} must be a supported language.",
        field: field,
        message: $"{field} must be a supported language.");

    /// <summary>
    /// Indicates that a language variant is duplicated.
    /// </summary>
    /// <param name="field">The invalid field.</param>
    /// <param name="language">The duplicated language.</param>
    /// <returns>A validation result.</returns>
    public static Result DuplicateVariantLanguage(
        string field,
        ContentCulture language) => Result.Invalid(
            detail: $"Public content {field} contains more than one {language} variant.",
            field: field,
            message: $"{field} contains a duplicate language variant.");

    /// <summary>
    /// Indicates that a supported language variant is missing.
    /// </summary>
    /// <param name="field">The invalid field.</param>
    /// <param name="language">The missing language.</param>
    /// <returns>A validation result.</returns>
    public static Result MissingVariantLanguage(
        string field,
        ContentCulture language) => Result.Invalid(
            detail: $"Public content {field} must include a {language} variant.",
            field: field,
            message: $"{field} is missing a supported language variant.");

    /// <summary>
    /// Indicates that content cannot be published while human review is required.
    /// </summary>
    /// <returns>A validation result.</returns>
    public static Result ReviewRequiredBeforePublishing() => Result.Invalid(
        detail: "Public content cannot be published while any language variant requires human review.",
        field: "publicationState",
        message: "Human review is required before publishing.");

    /// <summary>
    /// Indicates that content text is missing.
    /// </summary>
    /// <param name="field">The invalid field.</param>
    /// <returns>A validation result.</returns>
    public static Result EmptyText(string field) => Result.Invalid(
        detail: $"Public content {field} cannot be empty or whitespace.",
        field: field,
        message: $"{field} is required.");

    /// <summary>
    /// Indicates that content text is too long.
    /// </summary>
    /// <param name="field">The invalid field.</param>
    /// <param name="maxLength">The maximum allowed length.</param>
    /// <param name="actualLength">The actual length.</param>
    /// <returns>A validation result.</returns>
    public static Result TextTooLong(string field, int maxLength, int actualLength) => Result.Invalid(
        detail: $"Public content {field} cannot exceed {maxLength} characters. Received: {actualLength} characters.",
        field: field,
        message: $"{field} cannot exceed {maxLength} characters.");
}
