using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Request bodies for the public content endpoint tests.</summary>
internal static class PublicContentEndpointTestData
{
    /// <summary>Creates a reviewed welcome text in both supported languages.</summary>
    public static UpsertPublicContentRequest CreateWelcomeRequest()
    {
        var request = new UpsertPublicContentRequest { Id = Guid.CreateVersion7(), SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates };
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

    /// <summary>Creates the home hero content with a Portuguese variant that still needs human review.</summary>
    public static UpsertPublicContentRequest CreateWelcomeRequestInReview()
    {
        var request = new UpsertPublicContentRequest { Id = Guid.CreateVersion7(), SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates };
        request.Variants.Add(CreateWelcomeRequest().Variants.First());
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.PortugueseBrazil,
            Title = "Bem-vindo",
            Body = "Pedale conosco",
            RequiresHumanReview = true
        });
        return request;
    }

    /// <summary>Creates the home hero content with its Portuguese variant listed before the English one.</summary>
    public static UpsertPublicContentRequest CreatePortugueseFirstWelcomeRequest()
    {
        var request = new UpsertPublicContentRequest { Id = Guid.CreateVersion7(), SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates };
        foreach (var variant in CreateWelcomeRequest().Variants.Reverse())
        {
            request.Variants.Add(variant);
        }

        return request;
    }

    /// <summary>Creates the home hero content with only its English variant.</summary>
    public static UpsertPublicContentRequest CreateEnglishOnlyWelcomeRequest()
    {
        var request = new UpsertPublicContentRequest { Id = Guid.CreateVersion7(), SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates };
        request.Variants.Add(CreateWelcomeRequest().Variants.First());
        return request;
    }
}
