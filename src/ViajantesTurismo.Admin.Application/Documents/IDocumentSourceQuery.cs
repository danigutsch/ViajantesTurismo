using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Reads the booking and tour sources used by contract documents.</summary>
public interface IDocumentSourceQuery
{
    /// <summary>Reads the booking projection and identifies an unavailable customer referenced by the booking.</summary>
    Task<DocumentBookingSourceRead> ReadBooking(Guid bookingId, CancellationToken ct);

    /// <summary>Reads the current tour projection, or returns null when the tour is missing.</summary>
    Task<GetTourDto?> GetTourById(Guid id, CancellationToken ct);
}
