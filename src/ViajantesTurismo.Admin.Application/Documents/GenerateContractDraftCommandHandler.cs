using SharedKernel.Mediator;
using SharedKernel.Results;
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
    public async ValueTask<Result<Guid>> Handle(GenerateContractDraftCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        // The locale is request input, so reject it before an idempotent replay could answer in another language.
        // A template without an approved version is rejected after the replay check, when the source is prepared.
        var currentTemplate = _templates.SelectCurrent(command.TemplateId);
        var localeResult = currentTemplate.IsSuccess ? currentTemplate.Value.SelectLocale(command.Locale) : Result.Ok(string.Empty);
        if (localeResult.IsFailure)
        {
            command.DeferRejectionAudit(new DocumentRejectionAudit(DocumentAuditReasonCode.ValidationRejected, BookingId: command.BookingId));
            return localeResult.ConvertError<string, Guid>();
        }

        return await documentCommandIdempotency.Execute(command, commit => Prepare(command, commit, ct), ct);
    }

    private async Task<Result<Guid>> Prepare(
        GenerateContractDraftCommand command,
        DocumentCommandCommit commit,
        CancellationToken ct) =>
        await new BookingDocumentGeneration(queryService, tourStore, documentStore, documentBrandingSource, timeProvider, _templates)
            .Prepare(
                command,
                new BookingDocumentRequest(command.BookingId, command.TemplateId, command.TemplateVersion, command.LineageId),
                ContractDocumentDraftFactory.Create,
                commit,
                ct);
}
