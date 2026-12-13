using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;

/// <summary>Document store and query service that behave as if no document exists.</summary>
internal sealed class MissingDocumentServices : IDocumentStore, IDocumentQueryService
{
    /// <summary>Accepts the document without storing it.</summary>
    public Task Save(TravelDocument document, CancellationToken ct) => Task.CompletedTask;

    /// <summary>Returns no document.</summary>
    public Task<TravelDocument?> GetByDocumentId(Guid documentId, CancellationToken ct) =>
        Task.FromResult<TravelDocument?>(null);

    /// <summary>Returns no artifact.</summary>
    public Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct) =>
        Task.FromResult<ReadOnlyMemory<byte>?>(null);

    /// <summary>Purges nothing and returns zero.</summary>
    public Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult(new DocumentPurgeCounts(0, 0));

    /// <summary>Returns no document.</summary>
    public Task<GetDocumentDto?> GetById(Guid id, CancellationToken ct) =>
        Task.FromResult<GetDocumentDto?>(null);

    /// <summary>Returns no documents.</summary>
    public Task<IReadOnlyList<GetDocumentDto>> GetByIds(IReadOnlyList<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GetDocumentDto>>([]);

    /// <summary>Returns no documents.</summary>
    public Task<IReadOnlyList<GetDocumentSummaryDto>> ListForBooking(Guid bookingId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GetDocumentSummaryDto>>([]);

    /// <summary>Returns no audit metadata.</summary>
    public Task<DocumentAuditMetadata?> GetAuditMetadataById(Guid id, CancellationToken ct) =>
        Task.FromResult<DocumentAuditMetadata?>(null);
}
