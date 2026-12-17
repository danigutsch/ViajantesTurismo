using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.AuditTrail;
using SharedKernel.DocumentWorkflow;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Registers persistence for travel documents and the workflow lineages they belong to.</summary>
internal static class DocumentPersistenceServiceCollectionExtensions
{
    /// <summary>Adds the document store with its workflow storage and lifecycle evidence. The host registers the disposition holds.</summary>
    /// <param name="services">The Admin infrastructure service collection.</param>
    public static void AddDocumentPersistence(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddNpgsqlConstraintViolationParser();
        services.AddDocumentWorkflowStorage<AdminWriteDbContext>(DocumentArtifactBodyStorage.Configure);
        services.TryAddScoped<IAuditTrailSink<DocumentLifecycleAuditEntry>, DocumentLifecycleAuditTrailSink>();
        services.TryAddScoped<DocumentStore>();
        services.TryAddScoped<IDocumentStore>(static provider => provider.GetRequiredService<DocumentStore>());
    }
}
