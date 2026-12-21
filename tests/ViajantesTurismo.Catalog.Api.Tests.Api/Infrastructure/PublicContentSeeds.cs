using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Named starting states for public content in the in-memory content store.</summary>
internal static class PublicContentSeeds
{
    /// <summary>Stores published content under the key with an approved English and Brazilian Portuguese welcome variant.</summary>
    public static async Task SeedPublishedWelcome(this TestPublicContentStore store, string key, CancellationToken ct)
    {
        var english = Approved(PublicContentCultures.EnglishUnitedStates, "Welcome", "Ride with us");
        var portuguese = Approved(PublicContentCultures.PortugueseBrazil, "Bem-vindo", "Pedale conosco");
        var content = EditablePublicContent.Create(
            Guid.CreateVersion7(), key, PublicContentCultures.EnglishUnitedStates, [english, portuguese]);
        if (content.IsFailure)
        {
            throw new InvalidOperationException(content.ErrorDetails.Detail);
        }

        var publish = content.Value.Publish();
        if (publish.IsFailure)
        {
            throw new InvalidOperationException(publish.ErrorDetails.Detail);
        }

        await store.AddContent(content.Value, ct);
    }

    private static PublicContentVariant Approved(ContentCulture culture, string title, string body)
    {
        var variant = PublicContentVariant.Create(culture, title, body, null, null, null, requiresHumanReview: false);
        if (variant.IsFailure)
        {
            throw new InvalidOperationException(variant.ErrorDetails.Detail);
        }

        return variant.Value;
    }
}
