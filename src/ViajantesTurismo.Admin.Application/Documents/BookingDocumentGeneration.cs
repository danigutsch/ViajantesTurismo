using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Prepares the first revision of a document that belongs to an accepted booking: the source matrix of the booking,
/// its customers and tour, the branding snapshot and the current template version all have to be available.
/// </summary>
internal sealed class BookingDocumentGeneration(
    IDocumentSourceQuery queryService,
    ITourStore tourStore,
    IDocumentStore documentStore,
    DocumentBrandingSource documentBrandingSource,
    TimeProvider timeProvider,
    DocumentTemplateRegistry templates)
{
    /// <summary>Reads and validates the sources, creates the lineage, and commits it through the idempotency boundary.</summary>
    public async Task<Result<Guid>> Prepare(
        DocumentRejectionAuditedCommand<Result<Guid>> command,
        BookingDocumentRequest request,
        BookingDocumentContentFactory createContent,
        DocumentCommandCommit commit,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(createContent);
        ArgumentNullException.ThrowIfNull(commit);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var source = await queryService.ReadBooking(request.BookingId, ct);
        if (source.Result.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(source.AuditReasonCode, BookingId: request.BookingId));
            return source.Result.ConvertError<GetBookingDto, Guid>();
        }

        var booking = source.Result.Value;
        var tourAggregate = await tourStore.GetByBookingId(booking.Id, ct);
        if (tourAggregate is null)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.BookingNotFound, BookingId: booking.Id));
            return BookingErrors.BookingNotFound().ConvertError<Guid>();
        }

        var eligibility = tourAggregate.CanReceiveCustomerDocuments(booking.Id);
        if (eligibility.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, BookingId: booking.Id));
            return eligibility.ConvertError<Guid>();
        }

        var tour = await queryService.GetTourById(booking.TourId, ct);
        if (tour is null)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.TourNotFound, BookingId: booking.Id));
            return TourErrors.TourNotFound().ConvertError<Guid>();
        }

        var brandingResult = await documentBrandingSource.Capture(ct);
        if (brandingResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.BrandingUnavailable, BookingId: booking.Id));
            return brandingResult.ConvertError<DocumentBrandingSnapshotValues, Guid>();
        }

        var template = templates.IsCurrent(request.TemplateId, request.TemplateVersion)
            ? templates.Find(request.TemplateId, request.TemplateVersion)
            : null;
        if (template is null || template.DocumentType.BelongsToTour())
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, BookingId: booking.Id));
            return DocumentErrors.TemplateNotApproved().ConvertError<Guid>();
        }

        var contentResult = createContent(booking, tour, template, brandingResult.Value);
        if (contentResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, BookingId: booking.Id));
            return contentResult.ConvertError<DocumentDraftContent, Guid>();
        }

        var lineageResult = DocumentLineage.Create(
            booking.Id,
            template.DocumentType,
            template.Audience,
            contentResult.Value,
            now,
            command.AuditContext,
            request.LineageId);
        if (lineageResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, BookingId: booking.Id));
            return lineageResult.ConvertError<DocumentLineage, Guid>();
        }

        var lineage = lineageResult.Value;
        var draft = lineage.Revisions[0];
        return await commit(
            () =>
            {
                documentStore.Add(lineage);
                return Task.FromResult(Result.Ok(draft.Id));
            },
            lineage.Id,
            null,
            request.BookingId,
            null);
    }
}
