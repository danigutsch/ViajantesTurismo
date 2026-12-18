using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Staff;

/// <summary>Reads the staff directory as a caller with a role, to show whether the caller may decide.</summary>
internal static class StaffDirectoryProbe
{
    /// <summary>Returns the status that reading the directory gets over the given in-memory directory.</summary>
    public static async Task<HttpStatusCode> ReadStatus(InMemoryStaffDirectoryStore store, string role = "Admin")
    {
        await using var factory = StaffDirectoryTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        using var response = await client.GetAsync(new Uri("/api/v1/staff", UriKind.Relative), TestContext.Current.CancellationToken);
        return response.StatusCode;
    }
}
