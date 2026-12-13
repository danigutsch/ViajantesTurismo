using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;

/// <summary>Document query service that holds exactly one document read model.</summary>
internal sealed class SingleDocumentQueryService(GetDocumentDto document) : IDocumentQueryService
{
    /// <summary>Returns the held document for its identifier, and nothing for any other.</summary>
    public Task<GetDocumentDto?> GetById(Guid id, CancellationToken ct) =>
        Task.FromResult(id == document.Id ? document : null);

    /// <summary>Returns the held document for each time its identifier is requested.</summary>
    public Task<IReadOnlyList<GetDocumentDto>> GetByIds(IReadOnlyList<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GetDocumentDto>>([.. ids.Where(id => id == document.Id).Select(_ => document)]);

    /// <summary>Returns a summary of the held document for its booking, and nothing for any other.</summary>
    public Task<IReadOnlyList<GetDocumentSummaryDto>> ListForBooking(Guid bookingId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GetDocumentSummaryDto>>(bookingId != document.BookingId
            ? []
            :
            [
                new GetDocumentSummaryDto
                {
                    Id = document.Id,
                    Type = DocumentTypeDto.BookingConfirmationContract,
                    Revision = document.Revision,
                    Status = document.Status,
                    UpdatedAt = document.UpdatedAt
                }
            ]);

    /// <summary>Returns the audit metadata of the held document, and nothing for any other identifier.</summary>
    public Task<DocumentAuditMetadata?> GetAuditMetadataById(Guid id, CancellationToken ct) =>
        Task.FromResult(id == document.Id ? new DocumentAuditMetadata(document.BookingId, document.Revision) { TourId = document.TourId } : null);
}
