using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure;

/// <summary>Hosts the Admin API over the service doubles the test names, for one authenticated session.</summary>
internal sealed class AdminApiScenario : IAsyncDisposable
{
    private readonly WebApplicationFactory<ApiMarker> _factory;
    private readonly List<HttpClient> _otherClients = [];

    private AdminApiScenario(WebApplicationFactory<ApiMarker> factory, HttpClient client)
    {
        _factory = factory;
        Client = client;
    }

    /// <summary>Gets the host the session talks to.</summary>
    public WebApplicationFactory<ApiMarker> Factory => _factory;

    /// <summary>Gets the client signed in with the session's role, or with no credentials when the role is null.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Creates a host with the services <paramref name="configure" /> changes, and a session holding only <paramref name="role" />.</summary>
    public static AdminApiScenario Create(
        Action<IServiceCollection>? configure = null,
        string? role = "Admin",
        string? environment = null,
        Action<IDictionary<string, string?>>? configureConfiguration = null)
    {
        var factory = AdminApiTestHost.Create(configure, environment, configureConfiguration);
        return new AdminApiScenario(factory, factory.CreateClientAs(role));
    }

    /// <summary>Creates a host whose tokens also carry the raw <paramref name="permission" /> claim, for a session holding only <paramref name="role" />.</summary>
    public static AdminApiScenario WithRawPermissionClaim(string permission, string? role) =>
        Create(services => RawPermissionClaim.Add(services, permission), role);

    /// <summary>Creates a host whose customer store is <paramref name="customers" /> and whose unit of work is a fake, for a session holding only <paramref name="role" />.</summary>
    public static AdminApiScenario StoringCustomers(FakeCustomerStore customers, string? role = "Admin") =>
        Create(
            services =>
            {
                services.Replace(ServiceDescriptor.Scoped<ICustomerStore>(_ => customers));
                services.Replace(ServiceDescriptor.Scoped<IUnitOfWork, FakeUnitOfWork>());
            },
            role);

    /// <summary>Creates a host whose tour store is <paramref name="tours" /> and whose unit of work is a fake, for a session holding only <paramref name="role" />.</summary>
    public static AdminApiScenario StoringTours(FakeTourStore tours, string? role = "Admin") =>
        Create(
            services =>
            {
                services.Replace(ServiceDescriptor.Scoped<ITourStore>(_ => tours));
                services.Replace(ServiceDescriptor.Scoped<IUnitOfWork, FakeUnitOfWork>());
            },
            role);

    /// <summary>Creates a host whose tour store is <paramref name="tours" /> and whose unit of work is <paramref name="unitOfWork" />, which counts its saves.</summary>
    public static AdminApiScenario StoringTours(FakeTourStore tours, FakeUnitOfWork unitOfWork, string? role = "Admin") =>
        Create(
            services =>
            {
                services.Replace(ServiceDescriptor.Singleton<ITourStore>(tours));
                services.Replace(ServiceDescriptor.Singleton<IUnitOfWork>(unitOfWork));
            },
            role);

    /// <summary>Creates a host that also registers <paramref name="service" /> as the <typeparamref name="TService" />.</summary>
    public static AdminApiScenario Serving<TService>(TService service, string? role = "Admin")
        where TService : class =>
        Create(services => services.AddSingleton(service), role);

    /// <summary>Creates a host that registers <paramref name="service" /> as the only <typeparamref name="TService" />.</summary>
    public static AdminApiScenario Replacing<TService>(TService service, string? role = "Admin")
        where TService : class =>
        Create(
            services =>
            {
                services.RemoveAll<TService>();
                services.AddSingleton(service);
            },
            role);

    /// <summary>Creates another client of the host, signed in with <paramref name="role" /> or with no credentials when null.</summary>
    public HttpClient ClientAs(string? role)
    {
        var client = _factory.CreateClientAs(role);
        _otherClients.Add(client);
        return client;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        foreach (var client in _otherClients)
        {
            client.Dispose();
        }

        await _factory.DisposeAsync();
    }
}
