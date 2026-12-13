using SharedKernel.DocumentWorkflow;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Creates a new document revision without mutating prior artifacts.</summary>
public sealed class RegenerateDocumentDraftCommandHandler(
    IDocumentStore documentStore,
    IDocumentSourceQuery queryService,
    ITourStore tourStore,
    DocumentBrandingSource documentBrandingSource,
    TimeProvider timeProvider,
    DocumentCommandIdempotency documentCommandIdempotency,
    DocumentTemplateRegistry? templates = null)
    : ICommandHandler<RegenerateDocumentDraftCommand, Result<Guid>>
{
    private readonly DocumentTemplateRegistry _templates = templates ?? DocumentTemplates.Registry;

    /// <summary>Generates and persists the replacement revision.</summary>
    public async ValueTask<Result<Guid>> Handle(RegenerateDocumentDraftCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var document = await documentStore.GetByDocumentId(command.DocumentId, ct);
        var revision = document?.Lineage.GetRevision(command.DocumentId);
        return await documentCommandIdempotency.Execute(
            command,
            new DocumentCommandOperation(
                command.Scope,
                command.IdempotencyKey,
                command.TemplateId,
                command.TemplateVersion,
                document?.Id,
                new DocumentRejectionAudit(
                    DocumentAuditReasonCode.StateConflict,
                    command.DocumentId,
                    document?.BookingId,
                    revision?.Number,
                    document?.Id,
                    TourId: document?.TourId)),
            async ct => await Regenerate(command, document, revision, ct),
            ct);
    }

    private async ValueTask<Result<Guid>> Regenerate(
        RegenerateDocumentDraftCommand command, TravelDocument? document, DocumentRevision? current, CancellationToken ct)
    {
        if (document is null || current is null)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.DocumentNotFound);
            return DocumentErrors.DocumentNotFound().ConvertError<Guid>();
        }

        if (document.RequiresPaymentInstructionWorkflow)
        {
            return Domain.Payments.FinancialErrors.Invalid("paymentInstructionRegeneration").ConvertError<Guid>();
        }

        var now = timeProvider.GetUtcNow();
        var draft = document.TourId is { } tourId
            ? await CreateTourDraft(command, document, current, tourId, ct)
            : await CreateBookingDraft(command, document, current, document.BookingId!.Value, ct);
        if (draft.IsFailure)
        {
            return draft.ConvertError<TravelDocumentDraft, Guid>();
        }

        var replacement = document.Regenerate(current.Id, draft.Value, now, command.AuditContext);
        if (replacement.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.ValidationRejected, document, current);
            return replacement.ConvertError<DocumentRevision, Guid>();
        }

        await documentStore.Save(document, ct);
        return Result.Ok(replacement.Value.Id);
    }

    private async Task<Result<TravelDocumentDraft>> CreateBookingDraft(
        RegenerateDocumentDraftCommand command, TravelDocument document, DocumentRevision current, Guid bookingId, CancellationToken ct)
    {
        var source = await queryService.ReadBooking(bookingId, ct);
        if (source.Result.IsFailure)
        {
            command.DeferRejectionAudit(source.AuditReasonCode, document, current);
            return source.Result.ConvertError<GetBookingDto, TravelDocumentDraft>();
        }

        var booking = source.Result.Value;
        var tourAggregate = await tourStore.GetByBookingId(booking.Id, ct);
        if (tourAggregate is null)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.BookingNotFound, document, current);
            return BookingErrors.BookingNotFound().ConvertError<TravelDocumentDraft>();
        }

        var eligibility = tourAggregate.CanReceiveCustomerDocuments(booking.Id);
        if (eligibility.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document, current);
            return eligibility.ConvertError<TravelDocumentDraft>();
        }

        var tour = await queryService.GetTourById(booking.TourId, ct);
        if (tour is null)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.TourNotFound, document, current);
            return TourErrors.TourNotFound().ConvertError<TravelDocumentDraft>();
        }

        var inputs = await CaptureInputs(command, document, current, ct);
        if (inputs.IsFailure)
        {
            return inputs.ConvertError<(DocumentTemplate, CapturedBranding), TravelDocumentDraft>();
        }

        var (template, branding) = inputs.Value;
        var draft = document.Type == DocumentType.PartnerBriefing
            ? PartnerBriefingDraftFactory.Create(booking, tour, template, branding)
            : ContractDocumentDraftFactory.Create(booking, tour, template, branding);
        if (draft.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.ValidationRejected, document, current);
        }

        return draft;
    }

    private async Task<Result<TravelDocumentDraft>> CreateTourDraft(
        RegenerateDocumentDraftCommand command, TravelDocument document, DocumentRevision current, Guid tourId, CancellationToken ct)
    {
        var tour = await queryService.GetTourById(tourId, ct);
        if (tour is null)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.TourNotFound, document, current);
            return TourErrors.TourNotFound().ConvertError<TravelDocumentDraft>();
        }

        var inputs = await CaptureInputs(command, document, current, ct);
        if (inputs.IsFailure)
        {
            return inputs.ConvertError<(DocumentTemplate, CapturedBranding), TravelDocumentDraft>();
        }

        var (template, branding) = inputs.Value;
        var draft = TourPresentationDraftFactory.Create(tour, template, branding);
        if (draft.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.ValidationRejected, document, current);
        }

        return draft;
    }

    /// <summary>
    /// Captures the branding snapshot and selects the template. The command names the server-selected contract template;
    /// a revision of another document type is regenerated from the current approved template of its own type.
    /// </summary>
    private async Task<Result<(DocumentTemplate Template, CapturedBranding Branding)>> CaptureInputs(
        RegenerateDocumentDraftCommand command, TravelDocument document, DocumentRevision current, CancellationToken ct)
    {
        var brandingResult = await documentBrandingSource.Capture(ct);
        if (brandingResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.BrandingUnavailable, document, current);
            return brandingResult.ConvertError<CapturedBranding, (DocumentTemplate, CapturedBranding)>();
        }

        var requested = _templates.IsCurrent(command.TemplateId, command.TemplateVersion)
            ? _templates.Find(command.TemplateId, command.TemplateVersion)
            : null;
        var requestedNamesAnotherType = _templates.Templates.Any(template =>
            string.Equals(template.Id, command.TemplateId, StringComparison.Ordinal) && template.DocumentType != document.Type);
        var templateResult = requested is not null && requested.DocumentType == document.Type
            ? Result.Ok(requested)
            : requestedNamesAnotherType
                ? _templates.SelectCurrent(document.Type)
                : DocumentErrors.TemplateNotApproved().ConvertError<DocumentTemplate>();
        if (templateResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, document, current);
            return templateResult.ConvertError<DocumentTemplate, (DocumentTemplate, CapturedBranding)>();
        }

        return Result.Ok((templateResult.Value, brandingResult.Value));
    }
}
