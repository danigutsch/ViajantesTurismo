using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure;

/// <summary>Hosts the Admin API below the <see cref="AdminHypermediaPathBase.Prefix" /> mount path over deterministic in-memory stores.</summary>
internal sealed class AdminHypermediaScenario : IAsyncDisposable
{
    private readonly WebApplicationFactory<ApiMarker> _factory;
    private readonly List<HttpClient> _clients = [];

    private AdminHypermediaScenario(WebApplicationFactory<ApiMarker> factory, AdminHypermediaQueryProbe queries)
    {
        _factory = factory;
        Queries = queries;
    }

    /// <summary>Gets the known read projection the hosted API serves.</summary>
    public AdminHypermediaQueryProbe Queries
    {
        get;
    }

    /// <summary>Creates the mounted API with the real endpoints and mediator.</summary>
    public static AdminHypermediaScenario Create()
    {
        var customers = new FakeCustomerStore();
        var tours = new FakeTourStore();
        var queries = new AdminHypermediaQueryProbe(customers, tours);
        var factory = AdminApiTestHost.Create(services =>
        {
            services.AddSingleton<IStartupFilter, AdminHypermediaPathBase>();
            services.Replace(ServiceDescriptor.Singleton<ICustomerStore>(customers));
            services.Replace(ServiceDescriptor.Singleton<ITourStore>(tours));
            services.Replace(ServiceDescriptor.Singleton<IQueryService>(queries));
            services.Replace(ServiceDescriptor.Scoped<IUnitOfWork, FakeUnitOfWork>());
        });
        return new AdminHypermediaScenario(factory, queries);
    }

    /// <summary>Creates a client signed in with the role; the scenario disposes it.</summary>
    public HttpClient ClientAs(string role)
    {
        var client = _factory.CreateClientAs(role);
        _clients.Add(client);
        return client;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }

        await _factory.DisposeAsync();
    }
}
