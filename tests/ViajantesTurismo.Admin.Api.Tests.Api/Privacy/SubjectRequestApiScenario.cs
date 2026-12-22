using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Privacy;

/// <summary>Hosts the Admin API over in-memory data-subject request services, for one signed-in session.</summary>
internal sealed class SubjectRequestApiScenario : IAsyncDisposable
{
    /// <summary>The route of the data-subject requests.</summary>
    internal const string Endpoint = "/api/v1/privacy/subject-requests";

    private readonly WebApplicationFactory<ApiMarker> _factory;

    private SubjectRequestApiScenario(SubjectRequestTestServices services, string? role)
    {
        Services = services;
        _factory = services.CreateHost();
        Client = _factory.CreateClientAs(role);
    }

    /// <summary>Gets the in-memory services behind the host.</summary>
    public SubjectRequestTestServices Services
    {
        get;
    }

    /// <summary>Gets the client of the session.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Creates a host with no customers, cases or records.</summary>
    public static SubjectRequestApiScenario Empty(string? role = "Admin") => new(new SubjectRequestTestServices(), role);

    /// <summary>Creates a host with one customer, returned through <paramref name="customer" />.</summary>
    public static SubjectRequestApiScenario WithCustomer(out Customer customer, string? role = "Admin")
    {
        var services = new SubjectRequestTestServices();
        customer = EntityBuilders.BuildCustomer(null);
        services.Customers.Seed(customer);
        return new SubjectRequestApiScenario(services, role);
    }

    /// <summary>Creates a host with two active admins, the signed-in one and a second.</summary>
    public SubjectRequestApiScenario WithTwoActiveAdmins()
    {
        var now = SubjectRequestTestData.Now;
        Services.Staff.Add(StaffMember.RegisterInitial("test-user", "Ana", now).Value);
        Services.Staff.Add(StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, "test-user", now, ActiveStaff.Of(["test-user"])).Value);
        return this;
    }

    /// <summary>Opens a request of <paramref name="kind" /> for the customer and returns its identifier.</summary>
    /// <exception cref="InvalidOperationException">The host did not create the request.</exception>
    public async Task<Guid> OpenCase(Guid customerId, string kind, CancellationToken ct)
    {
        var caseId = Guid.CreateVersion7();
        using var opened = await Client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), SubjectRequestApiTestData.Open(caseId, customerId, kind), ct);
        _ = opened.EnsureSuccessStatusCode();
        return caseId;
    }

    /// <summary>Verifies the identity of the subject of the request.</summary>
    /// <exception cref="HttpRequestException">The host refused the verification.</exception>
    public async Task VerifyIdentity(Guid caseId, CancellationToken ct)
    {
        using var verified = await Client.PostAsJsonAsync(
            new Uri($"{Endpoint}/{caseId}/identity-verification", UriKind.Relative), SubjectRequestApiTestData.Verify(), ct);
        _ = verified.EnsureSuccessStatusCode();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }
}
