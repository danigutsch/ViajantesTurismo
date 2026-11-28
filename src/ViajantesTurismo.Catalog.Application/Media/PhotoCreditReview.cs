using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>A photo credit with its retained audit history.</summary>
/// <param name="Credit">The recorded credit.</param>
/// <param name="Audit">The audit records, oldest first.</param>
public sealed record PhotoCreditReview(PhotoCredit Credit, IReadOnlyList<PhotoCreditAuditRecord> Audit);
