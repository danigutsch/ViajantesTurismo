using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Tours;

/// <summary>Creates an Admin API session whose tours are stored in memory.</summary>
internal static class TourCreationApiScenario
{
    /// <summary>Creates a host with an in-memory tour store, signed in as an Admin.</summary>
    public static AdminApiScenario Create() =>
        AdminApiScenario.Create(services =>
        {
            services.Replace(ServiceDescriptor.Scoped<ITourStore, FakeTourStore>());
            services.Replace(ServiceDescriptor.Scoped<IUnitOfWork, FakeUnitOfWork>());
        });
}
