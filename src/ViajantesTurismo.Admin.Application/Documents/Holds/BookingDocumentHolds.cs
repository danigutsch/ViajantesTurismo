using SharedKernel.DispositionHold;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>
/// Answers whether a disposition hold restrains any document lineage generated for a booking. It relies on the
/// caller's open transaction and faults instead of answering when hold state cannot be determined.
/// </summary>
/// <param name="query">Lists the document lineages of the booking.</param>
/// <param name="gate">Checks those lineages for a hold.</param>
public sealed class BookingDocumentHolds(IDocumentHoldQuery query, DocumentHoldGate gate)
{
    /// <summary>Returns whether at least one document lineage of the booking is held at the current time.</summary>
    /// <param name="bookingId">The booking.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns><see langword="true" /> when a hold restrains a lineage of the booking.</returns>
    /// <exception cref="DispositionHoldStateUnknownException">Thrown when hold state cannot be determined.</exception>
    public async Task<bool> AnyHeld(Guid bookingId, CancellationToken ct)
    {
        var lineageIds = await query.FindLineageIdsOfBooking(bookingId, ct);
        return lineageIds.Count > 0 && (await gate.FindHeldLineages(lineageIds, ct)).Count > 0;
    }
}
