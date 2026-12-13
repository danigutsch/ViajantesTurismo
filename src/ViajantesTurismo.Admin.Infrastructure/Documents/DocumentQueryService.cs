using Microsoft.EntityFrameworkCore;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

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
    public async Task<GetDocumentDto?> GetById(Guid id, CancellationToken ct) =>
        await Load(id, ct) is { } document ? await Project(document, id, ct) : null;

    /// <inheritdoc />
    public async Task<IReadOnlyList<GetDocumentDto>> GetByIds(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var documents = new List<TravelDocument>();
        var projections = new List<GetDocumentDto>(ids.Count);
        foreach (var id in ids)
        {
            var document = documents.Find(loaded => loaded.Lineage.GetRevision(id) is not null);
            if (document is null)
            {
                document = await Load(id, ct);
                if (document is null)
                {
                    continue;
                }

                documents.Add(document);
            }

            if (await Project(document, id, ct) is { } projection)
            {
                projections.Add(projection);
            }
        }

        return projections;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<GetDocumentSummaryDto>> ListForBooking(Guid bookingId, CancellationToken ct)
    {
        var rows = await (
            from revision in lineages.Revisions
            join document in dbContext.TravelDocuments on revision.LineageId equals document.Id
            where document.BookingId == bookingId && document.Type != DocumentType.PaymentInstructions
            orderby document.Type, revision.Number descending
            select new
            {
                revision.Id,
                document.Type,
                revision.Number,
                revision.Status,
                revision.UpdatedAt
            })
            .ToArrayAsync(ct);

        return
        [
            .. rows.Select(row => new GetDocumentSummaryDto
            {
                Id = row.Id,
                Type = DocumentMapper.MapToDocumentTypeDto(row.Type),
                Revision = row.Number,
                Status = DocumentMapper.MapToDocumentStatusDto(row.Status),
                UpdatedAt = row.UpdatedAt.UtcDateTime
            })
        ];
    }

    /// <summary>Returns the booking or tour and the revision of the document for auditing, or null when not found.</summary>
    public async Task<DocumentAuditMetadata?> GetAuditMetadataById(Guid id, CancellationToken ct) =>
        await (
            from revision in lineages.Revisions
            join document in dbContext.TravelDocuments on revision.LineageId equals document.Id
            where revision.Id == id
            select new DocumentAuditMetadata(document.BookingId, revision.Number) { TourId = document.TourId })
            .SingleOrDefaultAsync(ct);

    private async Task<TravelDocument?> Load(Guid id, CancellationToken ct) =>
        await dbContext.TravelDocuments.Attach(await lineages.LoadByRevision(id, ct), ct);

    // A purge can remove the revision after its lineage was read; its facts are then gone and the revision is not found.
    private async Task<GetDocumentDto?> Project(TravelDocument document, Guid id, CancellationToken ct)
    {
        if (document.Lineage.GetRevision(id) is not { } revision || document.GetFacts(id) is null)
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
}
