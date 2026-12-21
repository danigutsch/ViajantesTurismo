using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Builds the tour requests that the API client tests send.</summary>
internal static class CatalogTourRequests
{
    /// <summary>Creates a presentation update that names only the tour and expects its first version.</summary>
    public static UpsertCatalogTourPresentationRequest Presentation(string title, string slug) =>
        new()
        {
            Title = title,
            Slug = slug,
            ExpectedVersion = 1
        };
}
