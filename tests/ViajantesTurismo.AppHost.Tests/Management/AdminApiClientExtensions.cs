using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.AppHost.Tests.Management;

/// <summary>Signs synthetic users in to an in-process Admin API.</summary>
internal static class AdminApiClientExtensions
{
    /// <summary>Creates a client of the Admin API that is authenticated as a user of the given role.</summary>
    public static HttpClient CreateClientAs(this WebApplicationFactory<ApiMarker> api, string role)
    {
        var client = api.CreateClient();
        ApiTestAuthentication.ConfigureAuthenticatedClient(client, CustomerOptionPostgreSqlScenario.Audience, role);
        return client;
    }

    /// <summary>Creates the typed customers client over an authenticated Admin API client, with its logging discarded.</summary>
    public static CustomersApiClient CreateCustomersClient(this HttpClient admin) =>
        new(admin, NullLogger<CustomersApiClient>.Instance);
}
