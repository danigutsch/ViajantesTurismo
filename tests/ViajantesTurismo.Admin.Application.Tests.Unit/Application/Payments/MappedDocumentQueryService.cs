using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Projects the revisions held by the in-memory document store with the production mapper.</summary>
/// <param name="documents">The document store holding the revisions.</param>
internal sealed class MappedDocumentQueryService(FakeDocumentStore documents) : IDocumentQueryService
{
    /// <summary>Gets the documents whose read projection is missing.</summary>
    public HashSet<Guid> Unprojected { get; } = [];

    /// <inheritdoc />
    public Task<GetDocumentDto?> GetById(Guid id, CancellationToken ct) =>
        Task.FromResult(!Unprojected.Contains(id) && documents.Documents.GetValueOrDefault(id) is { } document ? DocumentMapper.MapToGetDocumentDto(document) : null);

    /// <summary>Always throws because payment instruction projection never reads document audit metadata.</summary>
    public Task<DocumentAuditMetadata?> GetAuditMetadataById(Guid id, CancellationToken ct) =>
        throw new InvalidOperationException("Payment instruction projection must not read document audit metadata.");
}
