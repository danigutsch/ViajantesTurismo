using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Tours.Settings;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Tours;

/// <summary>Hosts the Admin API over in-memory tour settings, for one signed-in session.</summary>
internal sealed class TourSettingsApiScenario : IAsyncDisposable
{
    private readonly AdminApiScenario _api;

    private TourSettingsApiScenario(InMemoryTourSettingsStore store, string role)
    {
        Store = store;
        _api = AdminApiScenario.Create(
            services =>
            {
                services.Replace(ServiceDescriptor.Scoped<ITourSettingsStore>(_ => store));
                services.Replace(ServiceDescriptor.Scoped<ITourSettingsQuery>(_ => new InMemoryTourSettingsQuery(store)));
                services.Replace(ServiceDescriptor.Scoped<IUnitOfWork, FakeUnitOfWork>());
            },
            role);
    }

    /// <summary>Gets the in-memory settings the host reads and writes.</summary>
    public InMemoryTourSettingsStore Store
    {
        get;
    }

    /// <summary>Gets the client of the session.</summary>
    public HttpClient Client => _api.Client;

    /// <summary>Creates a host with no settings stored, signed in with <paramref name="role" />.</summary>
    public static TourSettingsApiScenario Unset(string role) => new(new InMemoryTourSettingsStore(), role);

    /// <summary>Creates another client of the host, signed in with <paramref name="role" />.</summary>
    public HttpClient ClientAs(string role) => _api.ClientAs(role);

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await _api.DisposeAsync();
}
