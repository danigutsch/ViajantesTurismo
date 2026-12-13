using SharedKernel.Domain;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Raised when staff acknowledged the source or template changes that a regenerated document revision carries.</summary>
/// <param name="ActorId">The pseudonymous actor identifier.</param>
/// <param name="CorrelationId">The bounded correlation identifier.</param>
/// <param name="DocumentId">The document revision.</param>
/// <param name="BookingId">The booking of the document, or null for a tour document.</param>
/// <param name="TourId">The tour of the document, or null for a booking document.</param>
/// <param name="DocumentRevision">The revision number.</param>
public sealed record DocumentChangesAcknowledgedDomainEvent(
    string ActorId,
    string CorrelationId,
    Guid DocumentId,
    Guid? BookingId,
    Guid? TourId,
    int DocumentRevision) : IDomainEvent;
