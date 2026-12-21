namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Builds the JSON that the Catalog API sends for a managed tour and its images.</summary>
internal static class CatalogTourJson
{
    /// <summary>The management details of a tour; the version property is left out when <paramref name="version" /> is null.</summary>
    public static string Tour(string title, string slug, bool isPublished = false, int? version = 1)
    {
        var versionProperty = version is null ? string.Empty : $"\"version\":{version},";
        return $$"""
            {
              "id":"11111111-1111-1111-1111-111111111111",
              "adminTourId":"22222222-2222-2222-2222-222222222222",
              "identifier":"TOUR-1",
              "title":"{{title}}",
              "slug":"{{slug}}",
              "isPublished":{{(isPublished ? "true" : "false")}},
              {{versionProperty}}
              "images":[],
              "updatedAt":"2026-06-25T10:00:00+00:00"
            }
            """;
    }

    /// <summary>A management image without responsive variants.</summary>
    public static string Image(string altText = "Cyclist on a mountain pass", bool requiresHumanReview = true, bool isAiGenerated = false) =>
        $$"""
            {
              "id":"33333333-3333-3333-3333-333333333333",
              "responsiveVariants":[],
              "altText":"{{altText}}",
              "isDecorative":false,
              "requiresHumanReview":{{(requiresHumanReview ? "true" : "false")}},
              "isAiGenerated":{{(isAiGenerated ? "true" : "false")}}
            }
            """;
}
