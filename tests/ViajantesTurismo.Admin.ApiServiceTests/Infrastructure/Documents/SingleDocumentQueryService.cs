using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.ApiServiceTests.Infrastructure.Documents;

/// <summary>Document query service that holds exactly one document read model.</summary>
internal sealed class SingleDocumentQueryService(GetDocumentDto document) : IDocumentQueryService
{
    /// <summary>Returns the held document for its identifier, and nothing for any other.</summary>
    public Task<GetDocumentDto?> GetById(Guid id, CancellationToken ct) =>
        Task.FromResult(id == document.Id ? document : null);

    /// <summary>Returns the audit metadata of the held document, and nothing for any other identifier.</summary>
    public Task<DocumentAuditMetadata?> GetAuditMetadataById(Guid id, CancellationToken ct) =>
        Task.FromResult(id == document.Id ? new DocumentAuditMetadata(document.BookingId, document.Revision) { TourId = document.TourId } : null);
}
