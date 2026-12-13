using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Generates the first revision of a document that belongs to an accepted booking: the source matrix of the booking,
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
    /// <summary>Reads and validates the sources, creates the document and stores it.</summary>
    public async ValueTask<Result<Guid>> Generate(
        DocumentRejectionAuditedCommand<Result<Guid>> command,
        BookingDocumentRequest request,
        BookingDocumentContentFactory createContent,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(createContent);

        var now = timeProvider.GetUtcNow();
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

        var document = await CreateDocument(command, request, booking, tour.Value, createContent, now, ct);
        if (document.IsFailure)
        {
            return document.ConvertError<TravelDocument, Guid>();
        }

        await documentStore.Save(document.Value, ct);
        return Result.Ok(document.Value.Lineage.Revisions[0].Id);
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

    private async Task<Result<TravelDocument>> CreateDocument(
        DocumentRejectionAuditedCommand<Result<Guid>> command,
        BookingDocumentRequest request,
        GetBookingDto booking,
        GetTourDto tour,
        BookingDocumentContentFactory createContent,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var branding = await documentBrandingSource.Capture(ct);
        if (branding.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.BrandingUnavailable, BookingId: booking.Id));
            return branding.ConvertError<CapturedBranding, TravelDocument>();
        }

        var template = templates.IsCurrent(request.TemplateId, request.TemplateVersion)
            ? templates.Find(request.TemplateId, request.TemplateVersion)
            : null;
        if (template is null || template.DocumentType.BelongsToTour())
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, BookingId: booking.Id));
            return DocumentErrors.TemplateNotApproved().ConvertError<TravelDocument>();
        }

        var draft = createContent(booking, tour, template, branding.Value);
        var document = draft.IsSuccess
            ? TravelDocument.Create(request.LineageId, template.DocumentType, template.Audience, draft.Value, now, command.AuditContext)
            : draft.ConvertError<TravelDocumentDraft, TravelDocument>();
        if (document.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, BookingId: booking.Id));
        }

        return document;
    }
}
