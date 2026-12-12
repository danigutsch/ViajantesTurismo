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
        var tour = await ReadTour(command, booking, ct);
        if (tour.IsFailure)
        {
            return tour.ConvertError<GetTourDto, Guid>();
        }

        var lineage = await CreateLineage(command, request, booking, tour.Value, createContent, now, ct);
        if (lineage.IsFailure)
        {
            return lineage.ConvertError<DocumentLineage, Guid>();
        }

        return await commit(
            () =>
            {
                documentStore.Add(lineage.Value);
                return Task.FromResult(Result.Ok(lineage.Value.Revisions[0].Id));
            },
            lineage.Value.Id,
            null,
            request.BookingId,
            null);
    }

    private async Task<Result<GetTourDto>> ReadTour(
        DocumentRejectionAuditedCommand<Result<Guid>> command,
        GetBookingDto booking,
        CancellationToken ct)
    {
        var aggregate = await tourStore.GetByBookingId(booking.Id, ct);
        if (aggregate is null)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.BookingNotFound, BookingId: booking.Id));
            return BookingErrors.BookingNotFound().ConvertError<GetTourDto>();
        }

        var eligibility = aggregate.CanReceiveCustomerDocuments(booking.Id);
        if (eligibility.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, BookingId: booking.Id));
            return eligibility.ConvertError<GetTourDto>();
        }

        var tour = await queryService.GetTourById(booking.TourId, ct);
        if (tour is null)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.TourNotFound, BookingId: booking.Id));
            return TourErrors.TourNotFound().ConvertError<GetTourDto>();
        }

        return Result.Ok(tour);
    }

    private async Task<Result<DocumentLineage>> CreateLineage(
        DocumentRejectionAuditedCommand<Result<Guid>> command,
        BookingDocumentRequest request,
        GetBookingDto booking,
        GetTourDto tour,
        BookingDocumentContentFactory createContent,
        DateTime now,
        CancellationToken ct)
    {
        var branding = await documentBrandingSource.Capture(ct);
        if (branding.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.BrandingUnavailable, BookingId: booking.Id));
            return branding.ConvertError<DocumentBrandingSnapshotValues, DocumentLineage>();
        }

        var template = templates.IsCurrent(request.TemplateId, request.TemplateVersion)
            ? templates.Find(request.TemplateId, request.TemplateVersion)
            : null;
        if (template is null || template.DocumentType.BelongsToTour())
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, BookingId: booking.Id));
            return DocumentErrors.TemplateNotApproved().ConvertError<DocumentLineage>();
        }

        var content = createContent(booking, tour, template, branding.Value);
        var lineage = content.IsSuccess
            ? DocumentLineage.Create(
                Guid.CreateVersion7(), booking.Id, template.DocumentType, template.Audience, content.Value, now, command.AuditContext)
            : content.ConvertError<DocumentDraftContent, DocumentLineage>();
        if (lineage.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, BookingId: booking.Id));
        }

        return lineage;
    }
}
