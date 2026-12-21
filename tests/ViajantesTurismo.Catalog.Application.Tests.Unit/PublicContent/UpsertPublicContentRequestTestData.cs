using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.PublicContent;

/// <summary>Builds upsert requests in a named starting state; each has a new identifier unless the state is about the identifier.</summary>
internal static class UpsertPublicContentRequestTestData
{
    /// <summary>Creates a valid request with a welcome variant in English and in Portuguese.</summary>
    public static UpsertPublicContentRequest WelcomeInBothLanguages() =>
        CreateWelcomeInBothLanguages(Guid.CreateVersion7());

    /// <summary>Creates a request whose identifier is empty and whose variants are otherwise valid.</summary>
    public static UpsertPublicContentRequest WithEmptyIdentifier() =>
        CreateWelcomeInBothLanguages(Guid.Empty);

    /// <summary>Creates a request whose Portuguese variant is flagged for human review.</summary>
    public static UpsertPublicContentRequest WithPortugueseNeedingReview()
    {
        var request = WelcomeInEnglishOnly();
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.PortugueseBrazil,
            Title = "Bem-vindo",
            Body = "Pedale conosco",
            RequiresHumanReview = true
        });
        return request;
    }

    /// <summary>Creates a request whose variant collection is missing.</summary>
    public static UpsertPublicContentRequest WithoutVariants() =>
        new()
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates,
            Variants = null!
        };

    /// <summary>Creates a request whose second variant entry is null.</summary>
    public static UpsertPublicContentRequest WithANullVariantEntry()
    {
        var request = WelcomeInEnglishOnly();
        request.Variants.Add(null!);
        return request;
    }

    /// <summary>Creates a request whose only variant has a blank title.</summary>
    public static UpsertPublicContentRequest WithABlankTitle()
    {
        var request = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates
        };
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.EnglishUnitedStates,
            Title = " ",
            Body = "Ride with us"
        });
        return request;
    }

    private static UpsertPublicContentRequest WelcomeInEnglishOnly()
    {
        var request = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates
        };
        request.Variants.Add(new PublicContentVariantDto
        {
            Language = PublicContentLanguageTags.EnglishUnitedStates,
            Title = "Welcome",
            Body = "Ride with us"
        });
        return request;
    }

    private static UpsertPublicContentRequest CreateWelcomeInBothLanguages(Guid id) =>
        new()
        {
            Id = id,
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates,
            Variants =
            [
                new PublicContentVariantDto { Language = PublicContentLanguageTags.EnglishUnitedStates, Title = "Welcome", Body = "Ride with us" },
                new PublicContentVariantDto { Language = PublicContentLanguageTags.PortugueseBrazil, Title = "Bem-vindo", Body = "Pedale conosco" }
            ]
        };
}
