using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Mediator;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Creates Admin API hosts whose endpoints dispatch to a test sender instead of the application handlers.</summary>
internal static class OutcomeTestHost
{
    /// <summary>Creates a host that dispatches to the sender, optionally changing the subject of every caller.</summary>
    /// <param name="sender">The sender every endpoint dispatches to.</param>
    /// <param name="rewriteSubject">Whether the subject of each caller is replaced.</param>
    /// <param name="subject">The replacement subject, or null to leave callers without one.</param>
    public static WebApplicationFactory<AdminApiHostEntryPoint> Create(ISender sender, bool rewriteSubject = false, string? subject = null) =>
        AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<ISender>();
            services.AddSingleton(sender);
            if (rewriteSubject)
            {
                SubjectClaimRewriter.Apply(services, subject);
            }
        });

    /// <summary>Creates a host that dispatches to the sender and reads tours, customers and bookings from the probe.</summary>
    public static (WebApplicationFactory<AdminApiHostEntryPoint> Factory, AdminHypermediaQueryProbe Queries) CreateWithReads(ISender sender)
    {
        var queries = new AdminHypermediaQueryProbe(new FakeCustomerStore(), new FakeTourStore());
        var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<ISender>();
            services.AddSingleton(sender);
            services.Replace(ServiceDescriptor.Singleton<IQueryService>(queries));
        });
        return (factory, queries);
    }
}
