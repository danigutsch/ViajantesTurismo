namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Names the routes that serve and manage a Catalog media image.</summary>
internal static class CatalogMediaRoutes
{
    /// <summary>The public route of a rendition, for example <c>640/jpg</c>.</summary>
    public static Uri PublicRendition(Guid imageId, string rendition = "640/jpg") =>
        new($"/api/v1/public/catalog/media/{imageId}/{rendition}", UriKind.Relative);

    /// <summary>The management preview route of a rendition, for example <c>640/jpg</c>.</summary>
    public static Uri ManagementPreview(Guid imageId, string rendition = "640/jpg") =>
        new($"/api/v1/catalog/media/images/{imageId}/preview/{rendition}", UriKind.Relative);

    /// <summary>The route that generates an accessibility draft for the image.</summary>
    public static Uri AccessibilityDraft(Guid imageId) =>
        new($"/api/v1/catalog/media/images/{imageId}/accessibility-draft", UriKind.Relative);

    /// <summary>The route that reviews the accessibility text of the image.</summary>
    public static Uri AccessibilityReview(Guid imageId) =>
        new($"/api/v1/catalog/media/images/{imageId}/accessibility-review", UriKind.Relative);
}
