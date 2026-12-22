namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure;

/// <summary>Names the caller a test client acts as.</summary>
internal static class AdminApiClientExtensions
{
    /// <summary>Creates a client signed in with the role, or with the host's own credentials when the role is null.</summary>
    public static HttpClient CreateClientAs(this WebApplicationFactory<ApiMarker> factory, string? role)
    {
        var client = factory.CreateClient();
        if (role is not null)
        {
            AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        }

        return client;
    }
}
