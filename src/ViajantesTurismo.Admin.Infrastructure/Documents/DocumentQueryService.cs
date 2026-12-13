using Microsoft.EntityFrameworkCore;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Provides no-tracking Admin document read projections.</summary>
internal sealed class DocumentQueryService(
    AdminReadDbContext dbContext,
    DocumentWorkflowReader<AdminReadDbContext> lineages,
    IDocumentSourceVersionReader sourceVersionReader) : IDocumentQueryService
{
    /// <summary>
    /// Returns the revision with its fields in document order, or null when not found. The read model states whether a
    /// restore replay requires the document to be regenerated.
    /// </summary>
    public async Task<GetDocumentDto?> GetById(Guid id, CancellationToken ct)
    {
        var document = await dbContext.TravelDocuments.Attach(await lineages.LoadByRevision(id, ct), ct);
        if (document?.Lineage.GetRevision(id) is not { } revision)
        {
            return null;
        }

        var currentVersion = Option.None<string>();
        if (document.CanAssessReviewFreshness(id))
        {
            var source = await sourceVersionReader.ReadFor(document, ct);
            currentVersion = source.Result.IsSuccess ? Option.Some(source.Result.Value) : currentVersion;
        }

        return DocumentMapper.MapToGetDocumentDto(document, revision, currentVersion);
    }

    /// <summary>Returns the booking or tour and the revision of the document for auditing, or null when not found.</summary>
    public async Task<DocumentAuditMetadata?> GetAuditMetadataById(Guid id, CancellationToken ct) =>
        await (
            from revision in lineages.Revisions
            join document in dbContext.TravelDocuments on revision.LineageId equals document.Id
            where revision.Id == id
            select new DocumentAuditMetadata(document.BookingId, revision.Number) { TourId = document.TourId })
            .SingleOrDefaultAsync(ct);
}
