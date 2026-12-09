using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Creates hosts that share one set of holds, pending releases and staff, each signed in as a different member.</summary>
/// <param name="documentId">The held document.</param>
/// <param name="staff">The staff directory.</param>
internal sealed class SharedReleaseHoldHost(Guid documentId, InMemoryStaffDirectoryStore staff)
{
    private readonly InMemoryDocumentHoldReleaseStore releases = new();
    private readonly Guid lineageId = Guid.CreateVersion7();

    /// <summary>Gets the holds every host works on.</summary>
    public InMemoryDispositionHoldStore Holds { get; } = new();

    /// <summary>Creates a host whose caller is the given member.</summary>
    /// <param name="subject">The member's subject identifier.</param>
    /// <returns>The host.</returns>
    public WebApplicationFactory<AdminApiHostEntryPoint> For(string subject) =>
        AdminApiTestHost.Create(services =>
        {
            var query = new FakeDocumentHoldQuery(Holds) { Releases = releases };
            query.LineageByDocument[documentId] = lineageId;
            services.RemoveAll<IDocumentHoldReleaseStore>();
            services.AddSingleton<IDocumentHoldReleaseStore>(releases);
            services.RemoveAll<IStaffDirectoryStore>();
            services.AddSingleton<IStaffDirectoryStore>(staff);
            services.RemoveAll<IDocumentHoldQuery>();
            services.AddSingleton<IDocumentHoldQuery>(query);
            services.RemoveAll<IDispositionHoldStore>();
            services.AddSingleton<IDispositionHoldStore>(Holds);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(new FakeUnitOfWork());
            SubjectClaimRewriter.Apply(services, subject);
        });
}
