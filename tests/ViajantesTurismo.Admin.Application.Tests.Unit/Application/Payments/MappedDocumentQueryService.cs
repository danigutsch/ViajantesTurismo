using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Projects the revisions held by the in-memory document store with the production mapper.</summary>
/// <param name="documents">The document store holding the revisions.</param>
internal sealed class MappedDocumentQueryService(FakeDocumentStore documents) : IDocumentQueryService
{
    /// <summary>Gets the documents whose read projection is missing.</summary>
    public HashSet<Guid> Unprojected { get; } = [];

    /// <inheritdoc />
    public async Task<GetDocumentDto?> GetById(Guid id, CancellationToken ct) =>
        !Unprojected.Contains(id) && await documents.GetByDocumentId(id, ct) is { } document
            ? DocumentMapper.MapToGetDocumentDto(document, document.Revision(id), default)
            : null;

    /// <inheritdoc />
    public async Task<IReadOnlyList<GetDocumentDto>> GetByIds(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        var projections = new List<GetDocumentDto>();
        foreach (var id in ids)
        {
            if (await GetById(id, ct) is { } projection)
            {
                projections.Add(projection);
            }
        }

        return projections;
    }

    /// <summary>Always throws because payment instruction projection never lists documents.</summary>
    public Task<IReadOnlyList<GetDocumentSummaryDto>> ListForBooking(Guid bookingId, CancellationToken ct) =>
        throw new InvalidOperationException("Payment instruction projection must not list documents.");

    /// <summary>Always throws because payment instruction projection never reads document audit metadata.</summary>
    public Task<DocumentAuditMetadata?> GetAuditMetadataById(Guid id, CancellationToken ct) =>
        throw new InvalidOperationException("Payment instruction projection must not read document audit metadata.");
}
