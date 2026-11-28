using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.ApiServiceTests.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.ApiServiceTests.Documents;

/// <summary>Composes the Admin API test host with in-memory hold services and one known synthetic document.</summary>
internal static class DocumentHoldTestHost
{
    /// <summary>Creates the host so <paramref name="documentId" /> resolves to a lineage and holds live in <paramref name="holds" />.; staff decisions read <paramref name="staff" />, empty by default.</summary>
    public static WebApplicationFactory<AdminApiHostEntryPoint> Create(
        Guid documentId,
        InMemoryDispositionHoldStore holds,
        CapturingDocumentAuditStore? auditStore = null,
        InMemoryStaffDirectoryStore? staff = null) =>
        AdminApiTestHost.Create(services =>
        {
            var releases = new InMemoryDocumentHoldReleaseStore();
            var query = new FakeDocumentHoldQuery(holds) { Releases = releases };
            services.RemoveAll<IDocumentHoldReleaseStore>();
            services.AddSingleton<IDocumentHoldReleaseStore>(releases);
            services.RemoveAll<IStaffDirectoryStore>();
            services.AddSingleton<IStaffDirectoryStore>(staff ?? new InMemoryStaffDirectoryStore());
            query.LineageByDocument[documentId] = Guid.CreateVersion7();
            services.RemoveAll<IDocumentHoldQuery>();
            services.AddSingleton<IDocumentHoldQuery>(query);
            services.RemoveAll<IDispositionHoldStore>();
            services.AddSingleton<IDispositionHoldStore>(holds);
            if (auditStore is not null)
            {
                services.RemoveAll<IDocumentAuditStore>();
                services.AddSingleton<IDocumentAuditStore>(auditStore);
            }

            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(new FakeUnitOfWork());
        });
}
