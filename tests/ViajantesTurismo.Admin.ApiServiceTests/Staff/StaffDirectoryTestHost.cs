using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.ApiServiceTests.Staff;

/// <summary>Creates an Admin API host whose staff directory lives in memory.</summary>
internal static class StaffDirectoryTestHost
{
    /// <summary>Creates the host over the given in-memory directory.</summary>
    public static WebApplicationFactory<AdminApiHostEntryPoint> Create(InMemoryStaffDirectoryStore store) =>
        AdminApiTestHost.Create(services =>
        {
            services.Replace(ServiceDescriptor.Scoped<IStaffDirectoryStore>(_ => store));
            services.Replace(ServiceDescriptor.Scoped<IStaffDirectoryQuery>(_ => new InMemoryStaffDirectoryQuery(store)));
            services.Replace(ServiceDescriptor.Scoped<IUnitOfWork, FakeUnitOfWork>());
        });
}
