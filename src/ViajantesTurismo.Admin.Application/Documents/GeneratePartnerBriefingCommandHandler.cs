using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Generates a partner briefing that carries only the partner allowlist of booking and tour fields.</summary>
public sealed class GeneratePartnerBriefingCommandHandler(
    IDocumentSourceQuery queryService,
    ITourStore tourStore,
    IDocumentStore documentStore,
    DocumentBrandingSource documentBrandingSource,
    TimeProvider timeProvider,
    DocumentCommandIdempotency documentCommandIdempotency,
    DocumentTemplateRegistry? templates = null)
    : ICommandHandler<GeneratePartnerBriefingCommand, Result<Guid>>
{
    private readonly DocumentTemplateRegistry _templates = templates ?? DocumentTemplates.Registry;

    /// <summary>Generates and persists the first partner briefing revision.</summary>
    public async ValueTask<Result<Guid>> Handle(GeneratePartnerBriefingCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        // WHY: The locale is request input, so reject it before an idempotent replay could answer in another language.
        var currentTemplate = _templates.SelectCurrent(command.TemplateId);
        var localeResult = currentTemplate.IsSuccess ? currentTemplate.Value.SelectLocale(command.Locale) : Result.Ok(string.Empty);
        if (localeResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, BookingId: command.BookingId));
            return localeResult.ConvertError<string, Guid>();
        }

        var request = new BookingDocumentRequest(command.BookingId, command.TemplateId, command.TemplateVersion, Guid.CreateVersion7());
        var generation = new BookingDocumentGeneration(queryService, tourStore, documentStore, documentBrandingSource, timeProvider, _templates);
        return await documentCommandIdempotency.Execute(
            command,
            new DocumentCommandOperation(
                command.Scope,
                command.IdempotencyKey,
                command.TemplateId,
                command.TemplateVersion,
                request.LineageId,
                new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, BookingId: command.BookingId)),
            async ct => await generation.Generate(command, request, PartnerBriefingDraftFactory.Create, ct),
            ct);
    }
}
