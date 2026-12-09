using Microsoft.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Provides no-tracking Admin document read projections.</summary>
internal sealed class DocumentQueryService(AdminReadDbContext dbContext, IDocumentSourceVersionReader sourceVersionReader) : IDocumentQueryService
{
    /// <summary>
    /// Returns the document with fields ordered by sort order, or null when not found. The read model states whether a
    /// restore replay requires the document to be regenerated.
    /// </summary>
    public async Task<GetDocumentDto?> GetById(Guid id, CancellationToken ct)
    {
        var document = await dbContext.DocumentDrafts
            .Include(document => document.Fields.OrderBy(field => field.SortOrder))
            .SingleOrDefaultAsync(document => document.Id == id, ct);

        if (document is null)
        {
            return null;
        }

        var projection = await Project(document, ct);
        return projection with
        {
            RequiresRegeneration = await RequiresRegeneration(document, ct)
        };
    }

    private async Task<GetDocumentDto> Project(DocumentDraft document, CancellationToken ct)
    {
        if (!document.CanAssessReviewFreshness)
        {
            return DocumentMapper.MapToGetDocumentDto(document);
        }

        var source = await sourceVersionReader.ReadFor(document, ct);
        var currentVersion = source.Result.IsSuccess ? Option.Some(source.Result.Value) : Option.None<string>();
        return DocumentMapper.MapToGetDocumentDto(document, currentVersion);
    }

    // Only a lineage that a restore replay marked is read; the lineage decides which of its revisions the mark covers.
    private async Task<bool> RequiresRegeneration(DocumentDraft document, CancellationToken ct)
    {
        var marked = await dbContext.DocumentLineages
            .SingleOrDefaultAsync(lineage => lineage.Id == document.DocumentLineageId && lineage.RegenerationRequiredRevisionId != null, ct);
        return marked is not null && marked.RequiresRegenerationOf(document);
    }

    /// <summary>Returns the booking and revision of the document for auditing, or null when not found.</summary>
    public async Task<DocumentAuditMetadata?> GetAuditMetadataById(Guid id, CancellationToken ct) =>
        await dbContext.DocumentDrafts
            .AsNoTracking()
            .Where(document => document.Id == id)
            .Select(document => new DocumentAuditMetadata(document.BookingId, document.Revision) { TourId = document.TourId })
            .SingleOrDefaultAsync(ct);
}
