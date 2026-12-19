using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Generates a tour presentation from public tour data; no booking or customer data is read.</summary>
public sealed class GenerateTourPresentationCommandHandler(
    IDocumentSourceQuery queryService,
    IDocumentStore documentStore,
    DocumentBrandingSource documentBrandingSource,
    TimeProvider timeProvider,
    DocumentCommandIdempotency documentCommandIdempotency,
    DocumentTemplateRegistry? templates = null)
    : ICommandHandler<GenerateTourPresentationCommand, Result<Guid>>
{
    private readonly DocumentTemplateRegistry _templates = templates ?? DocumentTemplates.Registry;

    /// <summary>Generates and persists the first tour presentation revision.</summary>
    public async ValueTask<Result<Guid>> Handle(GenerateTourPresentationCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        // WHY: The locale is request input, so reject it before an idempotent replay could answer in another language.
        var currentTemplate = _templates.SelectCurrent(command.TemplateId);
        var localeResult = currentTemplate.IsSuccess ? currentTemplate.Value.SelectLocale(command.Locale) : Result.Ok(string.Empty);
        if (localeResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, TourId: command.TourId));
            return localeResult.ConvertError<string, Guid>();
        }

        var lineageId = Guid.CreateVersion7();
        return await documentCommandIdempotency.Execute(
            command,
            new DocumentCommandOperation(
                command.Scope,
                command.IdempotencyKey,
                command.TemplateId,
                command.TemplateVersion,
                lineageId,
                new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, TourId: command.TourId)),
            async ct => await Generate(command, lineageId, ct),
            ct);
    }

    private async ValueTask<Result<Guid>> Generate(GenerateTourPresentationCommand command, Guid lineageId, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var tour = await queryService.GetTourById(command.TourId, ct);
        if (tour is null)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.TourNotFound, TourId: command.TourId));
            return TourErrors.TourNotFound().ConvertError<Guid>();
        }

        var brandingResult = await documentBrandingSource.Capture(ct);
        if (brandingResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.BrandingUnavailable, TourId: command.TourId));
            return brandingResult.ConvertError<CapturedBranding, Guid>();
        }

        var template = _templates.IsCurrent(command.TemplateId, command.TemplateVersion)
            ? _templates.Find(command.TemplateId, command.TemplateVersion)
            : null;
        if (template is null || !template.DocumentType.BelongsToTour())
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, TourId: command.TourId));
            return DocumentErrors.TemplateNotApproved().ConvertError<Guid>();
        }

        var draft = TourPresentationDraftFactory.Create(tour, template, brandingResult.Value);
        var document = draft.IsSuccess
            ? TravelDocument.Create(lineageId, template.DocumentType, template.Audience, draft.Value, now, command.AuditContext)
            : draft.ConvertError<TravelDocumentDraft, TravelDocument>();
        if (document.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, TourId: command.TourId));
            return document.ConvertError<TravelDocument, Guid>();
        }

        await documentStore.Save(document.Value, ct);
        return Result.Ok(document.Value.Lineage.Revisions[0].Id);
    }
}
