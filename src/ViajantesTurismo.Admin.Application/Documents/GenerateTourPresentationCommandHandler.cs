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

        // The locale is request input, so reject it before an idempotent replay could answer in another language.
        var currentTemplate = _templates.SelectCurrent(command.TemplateId);
        var localeResult = currentTemplate.IsSuccess ? currentTemplate.Value.SelectLocale(command.Locale) : Result.Ok(string.Empty);
        if (localeResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, TourId: command.TourId));
            return localeResult.ConvertError<string, Guid>();
        }

        return await documentCommandIdempotency.Execute(command, commit => Prepare(command, commit, ct), ct);
    }

    private async Task<Result<Guid>> Prepare(GenerateTourPresentationCommand command, DocumentCommandCommit commit, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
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
            return brandingResult.ConvertError<DocumentBrandingSnapshotValues, Guid>();
        }

        var template = _templates.IsCurrent(command.TemplateId, command.TemplateVersion)
            ? _templates.Find(command.TemplateId, command.TemplateVersion)
            : null;
        if (template is null || !template.DocumentType.BelongsToTour())
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, TourId: command.TourId));
            return DocumentErrors.TemplateNotApproved().ConvertError<Guid>();
        }

        var contentResult = TourPresentationDraftFactory.Create(tour, template, brandingResult.Value);
        if (contentResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, TourId: command.TourId));
            return contentResult.ConvertError<DocumentDraftContent, Guid>();
        }

        var lineageResult = DocumentLineage.CreateForTour(
            Guid.CreateVersion7(), tour.Id, template.DocumentType, template.Audience, contentResult.Value, now, command.AuditContext);
        if (lineageResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, TourId: command.TourId));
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
            null,
            null,
            command.TourId);
    }
}
