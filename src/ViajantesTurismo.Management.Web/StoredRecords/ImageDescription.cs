using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>The description of a photo in one language, as a reviewer sees and approves it.</summary>
/// <param name="Language">The language tag.</param>
/// <param name="AltText">The image description, or null for a decorative photo.</param>
/// <param name="Caption">The caption, when the photo has one.</param>
/// <param name="IsDecorative">Whether the photo needs no description.</param>
/// <param name="IsApproved">Whether a person approved the description.</param>
internal sealed record ImageDescription(string Language, string? AltText, string? Caption, bool IsDecorative, bool IsApproved)
{
    /// <summary>Returns the description of a stored photo. The photo itself has the one in the default language.</summary>
    /// <param name="image">The stored photo.</param>
    /// <param name="language">The language tag.</param>
    public static ImageDescription From(CatalogMediaImageDto image, string language)
    {
        var text = image.AccessibilityTexts.FirstOrDefault(value => string.Equals(value.Language, language, StringComparison.OrdinalIgnoreCase));
        if (text is not null)
        {
            return new ImageDescription(language, text.AltText, text.Caption, text.IsDecorative, !text.RequiresHumanReview);
        }

        return string.Equals(language, PublicContentLanguageTags.EnglishUnitedStates, StringComparison.OrdinalIgnoreCase)
            ? new ImageDescription(language, image.AltText, image.Caption, image.IsDecorative, !image.RequiresHumanReview)
            : new ImageDescription(language, AltText: null, Caption: null, IsDecorative: false, IsApproved: false);
    }
}
