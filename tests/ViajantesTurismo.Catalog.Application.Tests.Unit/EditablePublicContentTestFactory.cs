using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Factory for valid editable public content in tests.</summary>
internal static class EditablePublicContentTestFactory
{
    /// <summary>Creates content with en-US and pt-BR variants; pt-BR carries the human review flag. The identifier is new when the test does not need a known one.</summary>
    public static EditablePublicContent CreateContent(bool requiresHumanReview, string key = "home.hero", Guid? id = null)
    {
        var enUs = CreateVariant(PublicContentCultures.EnglishUnitedStates, requiresHumanReview: false);
        var ptBr = CreateVariant(PublicContentCultures.PortugueseBrazil, requiresHumanReview);
        var result = EditablePublicContent.Create(id ?? Guid.CreateVersion7(), key, PublicContentCultures.EnglishUnitedStates, [enUs, ptBr]);

        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    /// <summary>Creates the en-US and pt-BR variants that a content needs; the pt-BR variant carries the human review flag.</summary>
    public static PublicContentVariant[] CreateVariants(bool portugueseRequiresReview = false) =>
    [
        CreateVariant(PublicContentCultures.EnglishUnitedStates, requiresHumanReview: false),
        CreateVariant(PublicContentCultures.PortugueseBrazil, portugueseRequiresReview)
    ];

    /// <summary>Creates a valid variant for the language with fixed sample text.</summary>
    public static PublicContentVariant CreateVariant(ContentCulture language, bool requiresHumanReview)
    {
        var result = PublicContentVariant.Create(
            language,
            "Welcome",
            "Discover cycling tours.",
            "Welcome",
            "Discover cycling tours in Brazil.",
            "Cycling tours in Brazil",
            requiresHumanReview);

        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }
}
