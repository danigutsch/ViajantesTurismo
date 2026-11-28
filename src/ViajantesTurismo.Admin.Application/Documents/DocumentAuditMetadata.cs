namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Contains the minimal document metadata required for an audit record.</summary>
/// <param name="BookingId">The source booking, or <see langword="null"/> for a tour document.</param>
/// <param name="Revision">The document revision.</param>
public sealed record DocumentAuditMetadata(Guid? BookingId, int Revision)
{
    /// <summary>Gets the source tour of a tour document, or <see langword="null"/> for a booking document.</summary>
    public Guid? TourId
    {
        get; init;
    }
}
