using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.UnitTests.Endpoints;

/// <summary>Request bodies for the public content endpoint tests.</summary>
internal static class PublicContentEndpointTestData
{
    /// <summary>Creates a reviewed welcome text in both supported languages.</summary>
    public static UpsertPublicContentRequest CreateWelcomeRequest()
    {
        var request = new UpsertPublicContentRequest { SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates };
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.EnglishUnitedStates,
            Title = "Welcome",
            Body = "Ride with us"
        });
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.PortugueseBrazil,
            Title = "Bem-vindo",
            Body = "Pedale conosco"
        });
        return request;
    }
}
