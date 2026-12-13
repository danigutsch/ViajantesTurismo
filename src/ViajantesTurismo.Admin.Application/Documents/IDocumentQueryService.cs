using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Provides Admin-safe read projections for generated documents.</summary>
public interface IDocumentQueryService
{
    /// <summary>Gets one generated document revision by identifier.</summary>
    Task<GetDocumentDto?> GetById(Guid id, CancellationToken ct);

    /// <summary>Gets document revisions in the given order, leaving out the ones that do not exist.</summary>
    /// <remarks>Revisions of the same document are read together.</remarks>
    Task<IReadOnlyList<GetDocumentDto>> GetByIds(IReadOnlyList<Guid> ids, CancellationToken ct);

    /// <summary>
    /// Lists every revision of the documents generated for a booking, newest revision of each document first. Payment instructions
    /// are left out because they have their own workflow.
    /// </summary>
    Task<IReadOnlyList<GetDocumentSummaryDto>> ListForBooking(Guid bookingId, CancellationToken ct);

    /// <summary>Gets the minimal metadata required to record a document audit entry.</summary>
    Task<DocumentAuditMetadata?> GetAuditMetadataById(Guid id, CancellationToken ct);
}
