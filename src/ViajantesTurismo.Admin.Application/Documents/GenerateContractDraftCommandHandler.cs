using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Generates a classified customer-facing booking confirmation contract draft.
/// </summary>
public sealed class GenerateContractDraftCommandHandler(
    IDocumentSourceQuery queryService,
    ITourStore tourStore,
    IDocumentStore documentStore,
    DocumentBrandingSource documentBrandingSource,
    TimeProvider timeProvider,
    DocumentCommandIdempotency documentCommandIdempotency,
    DocumentTemplateRegistry? templates = null)
    : ICommandHandler<GenerateContractDraftCommand, Result<Guid>>
{
    private readonly DocumentTemplateRegistry _templates = templates ?? DocumentTemplates.Registry;

    /// <summary>Generates and persists a new draft revision.</summary>
    public ValueTask<Result<Guid>> Handle(GenerateContractDraftCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        // The locale is request input, so reject it before an idempotent replay could answer in another language.
        // A template without an approved version is rejected after the replay check, when the source is prepared.
        var currentTemplate = _templates.SelectCurrent(command.TemplateId);
        var localeResult = currentTemplate.IsSuccess ? currentTemplate.Value.SelectLocale(command.Locale) : Result.Ok(string.Empty);
        if (localeResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, BookingId: command.BookingId));
            return new(localeResult.ConvertError<string, Guid>());
        }

        return new(documentCommandIdempotency.Execute(command, commit => Prepare(command, commit, ct), ct));
    }

    private async Task<Result<Guid>> Prepare(
        GenerateContractDraftCommand command,
        DocumentCommandCommit commit,
        CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var source = await queryService.ReadBooking(command.BookingId, ct);
        if (source.Result.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(source.AuditReasonCode, BookingId: command.BookingId));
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

        var template = _templates.IsCurrent(command.TemplateId, command.TemplateVersion)
            ? _templates.Find(command.TemplateId, command.TemplateVersion)
            : null;
        if (template is null)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, BookingId: booking.Id));
            return DocumentErrors.TemplateNotApproved().ConvertError<Guid>();
        }

        var contentResult = ContractDocumentDraftFactory.Create(booking, tour, template, brandingResult.Value);
        if (contentResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, BookingId: booking.Id));
            return contentResult.ConvertError<DocumentDraftContent, Guid>();
        }

        var lineageResult = DocumentLineage.Create(
            booking.Id,
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            contentResult.Value,
            now,
            command.AuditContext,
            command.LineageId);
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
            command.BookingId,
            null);
    }
}
