using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Tours.Settings;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Tours;

/// <summary>Creates an Admin API host whose tour settings live in memory.</summary>
internal static class TourSettingsTestHost
{
    /// <summary>Creates the host over the given in-memory settings.</summary>
    public static WebApplicationFactory<ApiMarker> Create(InMemoryTourSettingsStore store) =>
        AdminApiTestHost.Create(services =>
        {
            services.Replace(ServiceDescriptor.Scoped<ITourSettingsStore>(_ => store));
            services.Replace(ServiceDescriptor.Scoped<ITourSettingsQuery>(_ => new InMemoryTourSettingsQuery(store)));
            services.Replace(ServiceDescriptor.Scoped<IUnitOfWork, FakeUnitOfWork>());
        });
}
