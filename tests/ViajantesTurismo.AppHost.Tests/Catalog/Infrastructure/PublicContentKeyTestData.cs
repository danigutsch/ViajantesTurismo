using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure;

/// <summary>Builds public content test data for the PostgreSQL key tests.</summary>
internal static class PublicContentKeyTestData
{
    /// <summary>Creates the welcome text in both supported languages.</summary>
    public static PublicContentVariant[] WelcomeVariants() =>
    [
        PublicContentVariant.Create(PublicContentCultures.EnglishUnitedStates, "Welcome", "Tour information", null, null, null, false).Value,
        PublicContentVariant.Create(PublicContentCultures.PortugueseBrazil, "Welcome", "Tour information", null, null, null, false).Value,
    ];
}
