using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Requests generation of a customer-facing booking confirmation contract draft.
/// </summary>
public sealed record GenerateContractDraftCommand(
    Guid BookingId,
    string TemplateId,
    string TemplateVersion,
    DocumentAuditContext AuditContext,
    IdempotencyKey IdempotencyKey) : DocumentRejectionAuditedCommand<Result<Guid>>(AuditContext)
{
    /// <summary>Gets the lineage identifier shared by every execution attempt.</summary>
    internal Guid LineageId { get; } = Guid.CreateVersion7();

    /// <summary>
    /// Gets the requested document locale, or <see langword="null"/> to use the template's declared locale.
    /// </summary>
    public string? Locale
    {
        get; init;
    }

    /// <inheritdoc />
    public override DocumentAuditOperation AuditOperation => DocumentAuditOperation.Generate;

    /// <summary>Creates a command using the current server-owned contract template.</summary>
    /// <param name="bookingId">The resource whose document is generated.</param>
    /// <param name="auditContext">Trusted metadata identifying the caller and request.</param>
    /// <param name="idempotencyKey">The required caller-supplied operation key.</param>
    public GenerateContractDraftCommand(Guid bookingId, DocumentAuditContext auditContext, IdempotencyKey idempotencyKey)
        : this(bookingId, DocumentTemplates.TourServiceContract.Id, DocumentTemplates.TourServiceContract.Version, auditContext, idempotencyKey)
    {
    }

    /// <summary>Gets the persisted operation and resource scope used for idempotency.</summary>
    public IdempotencyScope Scope => IdempotencyScope.From($"{DocumentCommandIdempotency.ScopePrefix}generate-contract-draft:{BookingId:N}");
}
