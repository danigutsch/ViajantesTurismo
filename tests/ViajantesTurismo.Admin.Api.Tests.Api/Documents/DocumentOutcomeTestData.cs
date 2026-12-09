using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Mediator;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Builds the document read model and host used by the document outcome tests.</summary>
internal static class DocumentOutcomeTestData
{
    /// <summary>Creates the read model of an approved booking contract revision.</summary>
    public static GetDocumentDto Document(Guid id, int revision) => new()
    {
        Id = id,
        BookingId = Guid.CreateVersion7(),
        Revision = revision,
        TemplateId = "tour-service-contract",
        TemplateVersion = "1",
        SourceVersion = "SOURCE-VERSION",
        Status = DocumentStatusDto.Approved,
        Fields = [],
        CreatedAt = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc),
        UpdatedAt = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc),
        HasFinalizedArtifact = false,
        RequiresRegeneration = false
    };

    /// <summary>Creates a host that reads only the given document, captures audits and dispatches commands to the sender.</summary>
    /// <param name="document">The only readable document.</param>
    /// <param name="sender">The sender document commands are dispatched to.</param>
    /// <param name="auditStore">The store that captures audit records.</param>
    /// <param name="documentStore">The store downloads read from, when the test downloads.</param>
    public static WebApplicationFactory<AdminApiHostEntryPoint> CreateHost(
        GetDocumentDto document, ISender sender, CapturingDocumentAuditStore auditStore, IDocumentStore? documentStore = null) =>
        AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<ISender>();
            services.AddSingleton(sender);
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(new SingleDocumentQueryService(document));
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(new FakeUnitOfWork());
            if (documentStore is not null)
            {
                services.RemoveAll<IDocumentStore>();
                services.AddSingleton(documentStore);
            }
        });
}
