using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Requests generation of a tour presentation for prospective clients; it belongs to the tour, not a booking.</summary>
/// <param name="TourId">The tour whose presentation is generated.</param>
/// <param name="TemplateId">The server-selected template identifier.</param>
/// <param name="TemplateVersion">The server-selected template version.</param>
/// <param name="AuditContext">Trusted metadata identifying the caller and request.</param>
/// <param name="IdempotencyKey">The required caller-supplied operation key.</param>
public sealed record GenerateTourPresentationCommand(
    Guid TourId,
    string TemplateId,
    string TemplateVersion,
    DocumentAuditContext AuditContext,
    IdempotencyKey IdempotencyKey) : DocumentRejectionAuditedCommand<Result<Guid>>(AuditContext)
{
    /// <summary>Creates a command using the current server-owned tour presentation template.</summary>
    /// <param name="tourId">The tour whose presentation is generated.</param>
    /// <param name="auditContext">Trusted metadata identifying the caller and request.</param>
    /// <param name="idempotencyKey">The required caller-supplied operation key.</param>
    public GenerateTourPresentationCommand(Guid tourId, DocumentAuditContext auditContext, IdempotencyKey idempotencyKey)
        : this(tourId, DocumentTemplates.TourPresentation.Id, DocumentTemplates.TourPresentation.Version, auditContext, idempotencyKey)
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
    public IdempotencyScope Scope => IdempotencyScope.From($"{DocumentCommandIdempotency.ScopePrefix}generate-tour-presentation:{TourId:N}");
}
