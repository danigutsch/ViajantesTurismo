using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Named public-content upsert requests, each differing from <see cref="Welcome" /> in one stated way.</summary>
internal static class PublicContentRequests
{
    /// <summary>Creates a request with an English and a Brazilian Portuguese welcome variant.</summary>
    public static UpsertPublicContentRequest Welcome(string sourceLanguage = PublicContentLanguageTags.EnglishUnitedStates) =>
        Create(sourceLanguage, EnglishWelcome(), PortugueseWelcome());

    /// <summary>Creates a welcome request whose Portuguese variant is marked as requiring human review.</summary>
    public static UpsertPublicContentRequest WithPortugueseNeedingReview()
    {
        var portuguese = PortugueseWelcome();
        portuguese.RequiresHumanReview = true;
        return Create(PublicContentLanguageTags.EnglishUnitedStates, EnglishWelcome(), portuguese);
    }

    /// <summary>Creates a welcome request whose English title is empty.</summary>
    public static UpsertPublicContentRequest WithBlankEnglishTitle()
    {
        var english = EnglishWelcome();
        english.Title = string.Empty;
        return Create(PublicContentLanguageTags.EnglishUnitedStates, english, PortugueseWelcome());
    }

    /// <summary>Creates a welcome request whose language tags use non-canonical casing and whose source is Portuguese.</summary>
    public static UpsertPublicContentRequest WithMixedCaseLanguageTags()
    {
        var english = EnglishWelcome();
        english.Language = "EN-us";
        var portuguese = PortugueseWelcome();
        portuguese.Language = "pt-br";
        return Create("pt-br", english, portuguese);
    }

    /// <summary>Creates a request with two Brazilian Portuguese variants.</summary>
    public static UpsertPublicContentRequest WithDuplicatedPortugueseVariant()
    {
        var first = EnglishWelcome();
        first.Language = PublicContentLanguageTags.PortugueseBrazil;
        return Create(PublicContentLanguageTags.EnglishUnitedStates, first, PortugueseWelcome());
    }

    /// <summary>Creates a request with only the English variant.</summary>
    public static UpsertPublicContentRequest EnglishOnly() =>
        Create(PublicContentLanguageTags.EnglishUnitedStates, EnglishWelcome());

    private static UpsertPublicContentRequest Create(string sourceLanguage, params PublicContentVariantDto[] variants)
    {
        var request = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = sourceLanguage
        };
        foreach (var variant in variants)
        {
            request.Variants.Add(variant);
        }

        return request;
    }

    private static PublicContentVariantDto EnglishWelcome() => new()
    {
        Language = PublicContentLanguageTags.EnglishUnitedStates,
        Title = "Welcome",
        Body = "Ride with us"
    };

    private static PublicContentVariantDto PortugueseWelcome() => new()
    {
        Language = PublicContentLanguageTags.PortugueseBrazil,
        Title = "Bem-vindo",
        Body = "Pedale conosco"
    };
}
