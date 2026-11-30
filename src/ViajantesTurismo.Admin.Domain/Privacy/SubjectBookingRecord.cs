using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>One booking that names the data subject as the principal traveller or the companion. It carries flags only, never values.</summary>
/// <param name="BookingId">The booking identifier.</param>
/// <param name="Status">The booking status.</param>
/// <param name="IsPrincipal">Whether the subject is the principal traveller rather than the companion.</param>
/// <param name="HasNotes">Whether the booking holds staff free text, its notes or a discount reason, which can contain personal data.</param>
/// <param name="HasFinancialRecords">Whether the booking holds payment or financial records.</param>
public sealed record SubjectBookingRecord(Guid BookingId, BookingStatus Status, bool IsPrincipal, bool HasNotes, bool HasFinancialRecords)
{
    /// <summary>Gets whether the trip is still pending or confirmed, so the booking still needs the customer's data.</summary>
    public bool IsActive => Status is BookingStatus.Pending or BookingStatus.Confirmed;
}
