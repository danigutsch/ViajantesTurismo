using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps generated-document domain objects to Admin-safe read DTOs.</summary>
public static class DocumentMapper
{
    /// <summary>Maps a document revision together with freshness warnings from its current source.</summary>
    /// <param name="document">The document.</param>
    /// <param name="revision">The revision of the document.</param>
    /// <param name="currentSourceVersion">The version of the source as it is now, or none when it cannot be read.</param>
    public static GetDocumentDto MapToGetDocumentDto(TravelDocument document, DocumentRevision revision, Option<string> currentSourceVersion)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(revision);

        var facts = document.GetFacts(revision.Id) ?? throw new ArgumentException("The revision belongs to another document.", nameof(revision));
        return new GetDocumentDto
        {
            Id = revision.Id,
            BookingId = document.BookingId,
            TourId = document.TourId,
            Revision = revision.Number,
            TemplateId = revision.Origin.TemplateId,
            TemplateVersion = revision.Origin.TemplateVersion,
            SourceVersion = revision.Origin.SourceVersion,
            Status = MapToDocumentStatusDto(revision.Status),
            Fields = [.. revision.Content.Sections
                .SelectMany(section => section.Fields)
                .Where(field => !DocumentLegalText.IsEvidenceField(field.Id))
                .Select(field => new GetDocumentFieldDto
                {
                    FieldId = field.Id,
                    Label = field.Label,
                    RenderedValue = field.RenderedValue,
                    IsEditable = field.IsEditable
                })],
            CreatedAt = revision.CreatedAt.UtcDateTime,
            UpdatedAt = revision.UpdatedAt.UtcDateTime,
            FinalizedAt = revision.FinalizedAt?.UtcDateTime,
            ReplacesDocumentId = revision.ReplacesRevisionId,
            HasFinalizedArtifact = revision.IsFinalized,
            RequiresManualReview = facts.RequiresManualReview,
            ManualReviewReasons = MapToDocumentManualReviewReasonsDto(facts.ManualReviewReasons),
            RequiresRegeneration = document.Lineage.RequiresRegenerationOf(revision),
            ReviewFreshnessWarnings = (DocumentReviewFreshnessWarningsDto)(int)document.AssessReviewFreshness(revision.Id, currentSourceVersion)
        };
    }

    /// <summary>Maps a document type to its public DTO representation.</summary>
    public static DocumentTypeDto MapToDocumentTypeDto(DocumentType type)
    {
        return type switch
        {
            DocumentType.BookingConfirmationContract => DocumentTypeDto.BookingConfirmationContract,
            DocumentType.PaymentInstructions => DocumentTypeDto.PaymentInstructions,
            DocumentType.PartnerBriefing => DocumentTypeDto.PartnerBriefing,
            DocumentType.TourPresentation => DocumentTypeDto.TourPresentation,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Invalid document type value.")
        };
    }

    /// <summary>Maps a document lifecycle status to its public DTO representation.</summary>
    public static DocumentStatusDto MapToDocumentStatusDto(DocumentLifecycleStatus status)
    {
        return status switch
        {
            DocumentLifecycleStatus.DraftGenerated => DocumentStatusDto.DraftGenerated,
            DocumentLifecycleStatus.InReview => DocumentStatusDto.InReview,
            DocumentLifecycleStatus.ChangesRequested => DocumentStatusDto.ChangesRequested,
            DocumentLifecycleStatus.Approved => DocumentStatusDto.Approved,
            DocumentLifecycleStatus.Finalized => DocumentStatusDto.Finalized,
            DocumentLifecycleStatus.Superseded => DocumentStatusDto.Superseded,
            DocumentLifecycleStatus.Voided => DocumentStatusDto.Voided,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Invalid document status value.")
        };
    }

    /// <summary>Maps the manual review reasons to their public DTO representation.</summary>
    public static DocumentManualReviewReasonsDto MapToDocumentManualReviewReasonsDto(DocumentManualReviewReasons reasons)
    {
        const DocumentManualReviewReasons known = DocumentManualReviewReasons.SourceChanged | DocumentManualReviewReasons.TemplateChanged;
        if ((reasons & ~known) != DocumentManualReviewReasons.None)
        {
            throw new ArgumentOutOfRangeException(nameof(reasons), reasons, "Invalid document manual review reasons value.");
        }

        return (DocumentManualReviewReasonsDto)(int)reasons;
    }
}
