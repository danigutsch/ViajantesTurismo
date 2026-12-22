namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Names the caller a test client acts as.</summary>
internal static class CatalogApiClientExtensions
{
    /// <summary>Creates a client signed in with the role, or with the host's own credentials when the role is null.</summary>
    public static HttpClient CreateClientAs(this WebApplicationFactory<CatalogApiMarker> factory, string? role)
    {
        var client = factory.CreateClient();
        if (role is not null)
        {
            CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
        }

        return client;
    }
}
