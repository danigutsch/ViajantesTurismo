using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Reads the current source version of the record a document revision belongs to.</summary>
public static class DocumentSourceVersionReaderExtensions
{
    /// <summary>Reads the tour version of a tour document, or the booking version of a booking document.</summary>
    /// <param name="reader">The source version reader.</param>
    /// <param name="document">The document revision.</param>
    /// <param name="ct">The cancellation token.</param>
    public static async Task<DocumentSourceVersionRead> ReadFor(
        this IDocumentSourceVersionReader reader, DocumentDraft document, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(document);

        return document switch
        {
            { TourId: { } tourId } => await reader.ReadTour(tourId, ct),
            { BookingId: { } bookingId } => await reader.Read(bookingId, ct),
            _ => throw new InvalidOperationException("A document revision belongs to a booking or a tour."),
        };
    }
}
