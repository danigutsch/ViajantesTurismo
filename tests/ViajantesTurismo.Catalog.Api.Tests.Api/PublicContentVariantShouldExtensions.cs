using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about a public content variant a visitor reads.</summary>
internal static class PublicContentVariantShouldExtensions
{
    /// <summary>Verifies that a variant was returned and carries the title.</summary>
    public static void ShouldHaveTitle(this PublicContentVariantDto? variant, string expectedTitle)
    {
        variant.ShouldNotBeNull().Title.ShouldBe(expectedTitle);
    }

    /// <summary>Verifies that the visitor reads the approved Brazilian Portuguese welcome, which needs no further review.</summary>
    public static void ShouldBeApprovedPortugueseWelcome(this PublicContentVariantDto? variant)
    {
        _ = variant.ShouldNotBeNull();
        variant.Language.ShouldBe(PublicContentLanguageTags.PortugueseBrazil);
        variant.Title.ShouldBe("Bem-vindo");
        variant.RequiresHumanReview.ShouldBeFalse();
    }
}
