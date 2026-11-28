using SharedKernel.Domain;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Represents metadata-only evidence of one successful document lifecycle operation.</summary>
/// <param name="ActorId">The opaque authenticated actor identifier.</param>
/// <param name="CorrelationId">The server-generated correlation identifier.</param>
/// <param name="DocumentId">The affected document revision.</param>
/// <param name="BookingId">The source booking, or <see langword="null"/> for a tour document.</param>
/// <param name="DocumentRevision">The affected revision number.</param>
/// <param name="Operation">The completed operation.</param>
public sealed record DocumentLifecycleAuditDomainEvent(
    string ActorId,
    string CorrelationId,
    Guid DocumentId,
    Guid? BookingId,
    int DocumentRevision,
    DocumentAuditOperation Operation) : IDomainEvent
{
    /// <summary>Gets the source tour of a tour document, or <see langword="null"/> for a booking document.</summary>
    public Guid? TourId
    {
        get; init;
    }
}
