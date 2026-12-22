using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Builds the public content entries that the API client tests save.</summary>
internal static class PublicContentRequests
{
    /// <summary>Creates an entry with an English and a Portuguese variant; only the Portuguese one requires human review.</summary>
    public static UpsertPublicContentRequest WelcomeInEnglishAndPortuguese()
    {
        var request = CatalogConflictResponses.CreateContent();
        request.Variants.Add(new PublicContentVariantDto { Language = PublicContentLanguageTags.EnglishUnitedStates, Title = "Welcome", Body = "Ride with us" });
        request.Variants.Add(new PublicContentVariantDto { Language = PublicContentLanguageTags.PortugueseBrazil, Title = "Bem-vindo", Body = "Pedale conosco", RequiresHumanReview = true });
        return request;
    }

    /// <summary>Creates an entry whose English variant has no title.</summary>
    public static UpsertPublicContentRequest WithAnUntitledEnglishVariant()
    {
        var request = CatalogConflictResponses.CreateContent();
        request.Variants.Add(new PublicContentVariantDto { Language = PublicContentLanguageTags.EnglishUnitedStates, Title = string.Empty, Body = "Ride with us" });
        request.Variants.Add(new PublicContentVariantDto { Language = PublicContentLanguageTags.PortugueseBrazil, Title = "Bem-vindo", Body = "Pedale conosco" });
        return request;
    }
}
