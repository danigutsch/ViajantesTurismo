namespace ViajantesTurismo.Admin.Domain.Tours;

/// <summary>Identifies a new booking: its own identifier, the booked tour and when it was made.</summary>
/// <param name="BookingId">The booking identifier chosen by the caller.</param>
/// <param name="TourId">The tour that was booked.</param>
/// <param name="CreatedAt">The captured UTC creation instant.</param>
internal readonly record struct BookingRegistration(Guid BookingId, Guid TourId, DateTime CreatedAt);
