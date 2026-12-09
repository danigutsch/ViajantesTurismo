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
        return await documentCommandIdempotency.Execute(command, commit => Prepare(command, commit, ct), ct);
    }

    private async Task<Result<Guid>> Prepare(
        RegenerateDocumentDraftCommand command,
        DocumentCommandCommit commit,
        CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var lineage = await documentStore.GetByDocumentId(command.DocumentId, ct);
        var current = lineage?.GetRevision(command.DocumentId);
        if (lineage is null || current is null)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.DocumentNotFound);
            return DocumentErrors.DocumentNotFound().ConvertError<Guid>();
        }

        if (lineage.RequiresPaymentInstructionWorkflow)
        {
            return Domain.Payments.FinancialErrors.Invalid("paymentInstructionRegeneration").ConvertError<Guid>();
        }

        var contentResult = current.TourId is { } tourId
            ? await PrepareTourContent(command, current, tourId, ct)
            : await PrepareBookingContent(command, current, current.BookingId!.Value, ct);
        if (contentResult.IsFailure)
        {
            return contentResult.ConvertError<DocumentDraftContent, Guid>();
        }

        return await commit(
            () =>
            {
                var replacementResult = lineage.CreateRevision(current.Id, contentResult.Value, now, command.AuditContext);
                if (replacementResult.IsFailure)
                {
                    command.DeferRejectionAudit(DocumentAuditReasonCode.ValidationRejected, current);
                    return Task.FromResult(replacementResult.ConvertError<DocumentDraft, Guid>());
                }

                return Task.FromResult(Result.Ok(replacementResult.Value.Id));
            },
            lineage.Id,
            current.Id,
            current.BookingId,
            current.Revision,
            current.TourId);
    }

    private async Task<Result<DocumentDraftContent>> PrepareBookingContent(
        RegenerateDocumentDraftCommand command, DocumentDraft current, Guid bookingId, CancellationToken ct)
    {
        var source = await queryService.ReadBooking(bookingId, ct);
        if (source.Result.IsFailure)
        {
            command.DeferRejectionAudit(source.AuditReasonCode, current);
            return source.Result.ConvertError<GetBookingDto, DocumentDraftContent>();
        }

        var booking = source.Result.Value;
        var tourAggregate = await tourStore.GetByBookingId(booking.Id, ct);
        if (tourAggregate is null)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.BookingNotFound, current);
            return BookingErrors.BookingNotFound().ConvertError<DocumentDraftContent>();
        }

        var eligibility = tourAggregate.CanReceiveCustomerDocuments(booking.Id);
        if (eligibility.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, current);
            return eligibility.ConvertError<DocumentDraftContent>();
        }

        var tour = await queryService.GetTourById(booking.TourId, ct);
        if (tour is null)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.TourNotFound, current);
            return TourErrors.TourNotFound().ConvertError<DocumentDraftContent>();
        }

        var inputs = await CaptureInputs(command, current, ct);
        if (inputs.IsFailure)
        {
            return inputs.ConvertError<(DocumentTemplate, DocumentBrandingSnapshotValues), DocumentDraftContent>();
        }

        var (template, branding) = inputs.Value;
        var contentResult = current.Type == DocumentType.PartnerBriefing
            ? PartnerBriefingDraftFactory.Create(booking, tour, template, branding)
            : ContractDocumentDraftFactory.Create(booking, tour, template, branding);
        if (contentResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.ValidationRejected, current);
        }

        return contentResult;
    }

    private async Task<Result<DocumentDraftContent>> PrepareTourContent(
        RegenerateDocumentDraftCommand command, DocumentDraft current, Guid tourId, CancellationToken ct)
    {
        var tour = await queryService.GetTourById(tourId, ct);
        if (tour is null)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.TourNotFound, current);
            return TourErrors.TourNotFound().ConvertError<DocumentDraftContent>();
        }

        var inputs = await CaptureInputs(command, current, ct);
        if (inputs.IsFailure)
        {
            return inputs.ConvertError<(DocumentTemplate, DocumentBrandingSnapshotValues), DocumentDraftContent>();
        }

        var (template, branding) = inputs.Value;
        var contentResult = TourPresentationDraftFactory.Create(tour, template, branding);
        if (contentResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.ValidationRejected, current);
        }

        return contentResult;
    }

    /// <summary>
    /// Captures the branding snapshot and selects the template. The command names the server-selected contract template;
    /// a revision of another document type is regenerated from the current approved template of its own type.
    /// </summary>
    private async Task<Result<(DocumentTemplate Template, DocumentBrandingSnapshotValues Branding)>> CaptureInputs(
        RegenerateDocumentDraftCommand command, DocumentDraft current, CancellationToken ct)
    {
        var brandingResult = await documentBrandingSource.Capture(ct);
        if (brandingResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.BrandingUnavailable, current);
            return brandingResult.ConvertError<DocumentBrandingSnapshotValues, (DocumentTemplate, DocumentBrandingSnapshotValues)>();
        }

        var requested = _templates.IsCurrent(command.TemplateId, command.TemplateVersion)
            ? _templates.Find(command.TemplateId, command.TemplateVersion)
            : null;
        var requestedNamesAnotherType = _templates.Templates.Any(template =>
            string.Equals(template.Id, command.TemplateId, StringComparison.Ordinal) && template.DocumentType != current.Type);
        var templateResult = requested is not null && requested.DocumentType == current.Type
            ? Result.Ok(requested)
            : requestedNamesAnotherType
                ? _templates.SelectCurrent(current.Type)
                : DocumentErrors.TemplateNotApproved().ConvertError<DocumentTemplate>();
        if (templateResult.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict, current);
            return templateResult.ConvertError<DocumentTemplate, (DocumentTemplate, DocumentBrandingSnapshotValues)>();
        }

        return Result.Ok((templateResult.Value, brandingResult.Value));
    }
}
