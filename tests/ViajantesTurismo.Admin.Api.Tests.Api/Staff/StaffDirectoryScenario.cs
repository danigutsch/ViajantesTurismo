using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Staff;

/// <summary>Hosts the Admin API over an in-memory staff directory, for one authenticated session.</summary>
internal sealed class StaffDirectoryScenario : IAsyncDisposable
{
    private const string Endpoint = "/api/v1/staff";

    private readonly WebApplicationFactory<ApiMarker> _factory;

    private StaffDirectoryScenario(WebApplicationFactory<ApiMarker> factory, HttpClient client, InMemoryStaffDirectoryStore store)
    {
        _factory = factory;
        Client = client;
        Store = store;
    }

    /// <summary>Gets the client signed in with the session's role.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Gets the directory the hosted API reads and writes.</summary>
    public InMemoryStaffDirectoryStore Store
    {
        get;
    }

    /// <summary>
    /// Creates a host whose one session holds only <paramref name="role" />. The directory starts empty unless a
    /// <paramref name="store" /> is given, and <paramref name="configure" /> changes the services, for example the session's claims.
    /// </summary>
    public static StaffDirectoryScenario Create(
        string role = "Admin", InMemoryStaffDirectoryStore? store = null, Action<IServiceCollection>? configure = null)
    {
        var directory = store ?? new InMemoryStaffDirectoryStore();
        var factory = AdminApiTestHost.Create(services =>
        {
            services.Replace(ServiceDescriptor.Scoped<IStaffDirectoryStore>(_ => directory));
            services.Replace(ServiceDescriptor.Scoped<IStaffDirectoryQuery>(_ => new InMemoryStaffDirectoryQuery(directory)));
            services.Replace(ServiceDescriptor.Scoped<IUnitOfWork, FakeUnitOfWork>());
            configure?.Invoke(services);
        });
        return new StaffDirectoryScenario(factory, factory.CreateClientAs(role), directory);
    }

    /// <summary>Registers the signed-in admin as the first member and returns the member's identifier.</summary>
    public async Task<Guid> RegisterSignedInAdmin(CancellationToken ct)
    {
        using var ensured = await Client.PostAsync(new Uri(Endpoint + "/initial-member", UriKind.Relative), null, ct);
        ensured.EnsureSuccessStatusCode();
        return Store.Members.Single().Id;
    }

    /// <summary>Registers an operator and returns the member's identifier.</summary>
    public async Task<Guid> RegisterOperator(string subjectId, string displayName, CancellationToken ct)
    {
        var input = new CreateStaffMemberDto
        {
            Id = Guid.CreateVersion7(),
            SubjectId = subjectId,
            DisplayName = displayName,
            Role = StaffRoleDto.Operator,
        };
        using var added = await Client.PostAsJsonAsync(new Uri(Endpoint, UriKind.Relative), input, ct);
        added.EnsureSuccessStatusCode();
        return input.Id;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }
}
