namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Identifies the booking, template version and lineage of a booking document generation request.</summary>
/// <param name="BookingId">The source booking.</param>
/// <param name="TemplateId">The requested template identifier.</param>
/// <param name="TemplateVersion">The requested template version.</param>
/// <param name="LineageId">The lineage identifier shared by every execution attempt.</param>
internal sealed record BookingDocumentRequest(Guid BookingId, string TemplateId, string TemplateVersion, Guid LineageId);
