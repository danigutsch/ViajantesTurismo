using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;

/// <summary>Replaces what a document command touches with doubles the test chooses.</summary>
internal static class DocumentCommandDoubles
{
    /// <summary>Uses the given doubles, with an idempotency store that never finds a completed command.</summary>
    public static void UseDocumentCommandDoubles(
        this IServiceCollection services,
        IDocumentStore store,
        IDocumentQueryService query,
        IDocumentAuditStore audit,
        IUnitOfWork unitOfWork)
    {
        services.RemoveAll<IIdempotencyStore>();
        services.AddSingleton<IIdempotencyStore, UncompletedDocumentIdempotencyStore>();
        services.RemoveAll<IDocumentStore>();
        services.AddSingleton(store);
        services.RemoveAll<IDocumentQueryService>();
        services.AddSingleton(query);
        services.RemoveAll<IDocumentAuditStore>();
        services.AddSingleton(audit);
        services.RemoveAll<IUnitOfWork>();
        services.AddSingleton(unitOfWork);
    }
}
