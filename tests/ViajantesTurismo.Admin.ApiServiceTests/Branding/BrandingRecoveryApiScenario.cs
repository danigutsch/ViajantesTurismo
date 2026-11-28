using Microsoft.AspNetCore.Routing;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Branding.Contracts.IntegrationEvents.Branding;

namespace ViajantesTurismo.Admin.ApiServiceTests.Branding;

/// <summary>Hosts the Admin API over in-memory Branding stores for a company whose only staff member holds the Admin role.</summary>
internal sealed class BrandingRecoveryApiScenario : IAsyncDisposable
{
    private readonly WebApplicationFactory<AdminApiHostEntryPoint> _factory;
    private readonly HttpClient _client;

    private BrandingRecoveryApiScenario(
        WebApplicationFactory<AdminApiHostEntryPoint> factory,
        HttpClient client,
        FakeBrandingProjectionStore projection,
        FakeBrandingRecoveryActionStore actions)
    {
        _factory = factory;
        _client = client;
        Projection = projection;
        Actions = actions;
        Recovery = new BrandingProjectionRecoveryApiClient(client);
    }

    /// <summary>Gets the subject the test authentication assigns to the sole Admin.</summary>
    public static string AdminSubject => "test-user";

    /// <summary>Gets the projection store the Admin API and the simulated worker share.</summary>
    public FakeBrandingProjectionStore Projection
    {
        get;
    }

    /// <summary>Gets the recovery action audit.</summary>
    public FakeBrandingRecoveryActionStore Actions
    {
        get;
    }

    /// <summary>Gets the typed Management client bound to the Admin session.</summary>
    public IBrandingProjectionRecoveryApiClient Recovery
    {
        get;
    }

    /// <summary>Gets the routed endpoints of the hosted Admin API.</summary>
    public IEnumerable<RouteEndpoint> Routes => AdminApiTestHost.ReadRoutes(_factory);

    /// <summary>Creates the scenario with one authenticated session holding only the Admin role.</summary>
    public static BrandingRecoveryApiScenario CreateForSoleAdmin()
    {
        var projection = new FakeBrandingProjectionStore();
        var actions = new FakeBrandingRecoveryActionStore();
        var factory = AdminApiTestHost.Create(services =>
        {
            services.AddSingleton<IBrandingProjectionStore>(projection);
            services.AddSingleton<IBrandingRecoveryActionStore>(actions);
        });
        var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        return new BrandingRecoveryApiScenario(factory, client, projection, actions);
    }

    /// <summary>Creates a Branding revision event without a logo.</summary>
    public static BrandingSettingsChangedIntegrationEvent Revision(Guid epoch, long revision, string brandName = "Viajantes") => new(
        Guid.CreateVersion7(),
        new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero),
        epoch,
        revision,
        brandName,
        "#0F766E",
        "#F97316",
        "#FFFBF5",
        "#1F2937",
        "Georgia",
        "system-ui",
        null,
        null,
        null,
        null);

    /// <summary>Applies one delivered Branding revision the way the Admin integration event worker does.</summary>
    public Task Deliver(BrandingSettingsChangedIntegrationEvent revision, CancellationToken ct) =>
        new BrandingProjectionApplier(Projection, TimeProvider.System).Apply(revision, ct);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }
}
