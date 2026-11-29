namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Reads the current source-data version a booking or tour document would be generated from.</summary>
public interface IDocumentSourceVersionReader
{
    /// <summary>Reads the current source version for a booking, or a failure naming the source that is gone.</summary>
    /// <param name="bookingId">The booking that sourced the document.</param>
    /// <param name="ct">The cancellation token.</param>
    Task<DocumentSourceVersionRead> Read(Guid bookingId, CancellationToken ct);

    /// <summary>Reads the current source version of a tour document, or a failure when the tour is gone.</summary>
    /// <param name="tourId">The tour that sourced the document.</param>
    /// <param name="ct">The cancellation token.</param>
    Task<DocumentSourceVersionRead> ReadTour(Guid tourId, CancellationToken ct);
}
