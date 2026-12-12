using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Requests generation of a partner briefing for one accepted booking, without customer personal data.</summary>
/// <param name="BookingId">The booking whose partner briefing is generated.</param>
/// <param name="TemplateId">The server-selected template identifier.</param>
/// <param name="TemplateVersion">The server-selected template version.</param>
/// <param name="AuditContext">Trusted metadata identifying the caller and request.</param>
/// <param name="IdempotencyKey">The required caller-supplied operation key.</param>
public sealed record GeneratePartnerBriefingCommand(
    Guid BookingId,
    string TemplateId,
    string TemplateVersion,
    DocumentAuditContext AuditContext,
    IdempotencyKey IdempotencyKey) : DocumentRejectionAuditedCommand<Result<Guid>>(AuditContext)
{
    /// <summary>Creates a command using the current server-owned partner briefing template.</summary>
    /// <param name="bookingId">The booking whose partner briefing is generated.</param>
    /// <param name="auditContext">Trusted metadata identifying the caller and request.</param>
    /// <param name="idempotencyKey">The required caller-supplied operation key.</param>
    public GeneratePartnerBriefingCommand(Guid bookingId, DocumentAuditContext auditContext, IdempotencyKey idempotencyKey)
        : this(bookingId, DocumentTemplates.TourPartnerBriefing.Id, DocumentTemplates.TourPartnerBriefing.Version, auditContext, idempotencyKey)
    {
    }

    /// <summary>Gets the lineage identifier shared by every execution attempt.</summary>
    internal Guid LineageId { get; } = Guid.CreateVersion7();

    /// <summary>Gets the requested document locale, or <see langword="null"/> to use the template's declared locale.</summary>
    public string? Locale
    {
        get; init;
    }

    /// <inheritdoc />
    public override DocumentAuditOperation AuditOperation => DocumentAuditOperation.Generate;

    /// <summary>Gets the persisted operation and resource scope used for idempotency.</summary>
    public IdempotencyScope Scope => IdempotencyScope.From($"{DocumentCommandIdempotency.ScopePrefix}generate-partner-briefing:{BookingId:N}");
}
