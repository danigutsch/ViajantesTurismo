namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Names the management routes of a Catalog tour.</summary>
internal static class CatalogTourRoutes
{
    /// <summary>The route of the tour itself.</summary>
    public static Uri Tour(Guid tourId) => new($"/api/v1/catalog/tours/{tourId}", UriKind.Relative);

    /// <summary>The route that saves the presentation of the tour.</summary>
    public static Uri Presentation(Guid tourId) => new($"/api/v1/catalog/tours/{tourId}/presentation", UriKind.Relative);

    /// <summary>The route that publishes the tour.</summary>
    public static Uri Publish(Guid tourId) => new($"/api/v1/catalog/tours/{tourId}/publish", UriKind.Relative);

    /// <summary>The route that unpublishes the tour.</summary>
    public static Uri Unpublish(Guid tourId) => new($"/api/v1/catalog/tours/{tourId}/unpublish", UriKind.Relative);

    /// <summary>The route that lists and uploads the images of the tour.</summary>
    public static Uri Images(Guid tourId) => new($"/api/v1/catalog/tours/{tourId}/images", UriKind.Relative);
}
