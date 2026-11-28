using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.ApiServiceTests.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.ApiServiceTests.Documents;

/// <summary>Creates an Admin API host whose document sources are all missing, with capturing audit and write fakes.</summary>
internal static class AudienceDocumentTestHost
{
    /// <summary>Creates the host with the given audit store, unit of work and idempotency store.</summary>
    public static WebApplicationFactory<AdminApiHostEntryPoint> Create(
        CapturingDocumentAuditStore auditStore, FakeUnitOfWork unitOfWork, IIdempotencyStore idempotencyStore)
    {
        var missingDocuments = new MissingDocumentServices();
        return AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IQueryService>();
            services.AddSingleton<IQueryService, MissingDocumentSourceQueries>();
            services.RemoveAll<IDocumentSourceQuery>();
            services.AddSingleton<IDocumentSourceQuery, MissingDocumentSourceQueries>();
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton(idempotencyStore);
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(missingDocuments);
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(missingDocuments);
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(unitOfWork);
        });
    }
}
