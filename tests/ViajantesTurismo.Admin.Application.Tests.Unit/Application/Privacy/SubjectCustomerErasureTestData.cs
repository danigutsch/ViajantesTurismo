using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;

/// <summary>Builds synthetic tours with bookings for the customer erasure tests.</summary>
internal static class SubjectCustomerErasureTestData
{
    /// <summary>Stores a tour with one completed booking for the customer that carries staff notes, and returns the booking.</summary>
    public static Booking CompletedBookingWithNotes(SubjectRequestHarness harness, Guid customerId)
    {
        ArgumentNullException.ThrowIfNull(harness);
        var tour = EntityBuilders.BuildTour();
        var booking = tour.AddBooking(
            Guid.CreateVersion7(),
            TourBookingRequest.CreateSingle(customerId, BikeType.Regular, RoomType.DoubleOccupancy, BookingDiscountDefinition.None),
            harness.Clock.GetUtcNow().UtcDateTime).Value;
        if (tour.ConfirmBooking(booking.Id).IsFailure || tour.CompleteBooking(booking.Id).IsFailure
            || tour.UpdateBookingNotes(booking.Id, "Prefers the window seat").IsFailure)
        {
            throw new InvalidOperationException("The synthetic booking could not be prepared.");
        }

        harness.Tours.Add(tour);
        return booking;
    }

    /// <summary>Stores a tour with one completed booking for the customer whose discount carries a staff-written reason, and returns the booking.</summary>
    public static Booking CompletedBookingWithDiscountReason(SubjectRequestHarness harness, Guid customerId)
    {
        ArgumentNullException.ThrowIfNull(harness);
        var tour = EntityBuilders.BuildTour();
        var booking = tour.AddBooking(
            Guid.CreateVersion7(),
            TourBookingRequest.CreateSingle(
                customerId, BikeType.Regular, RoomType.DoubleOccupancy, BookingDiscountDefinition.Percentage(10m, "Returning after knee surgery")),
            harness.Clock.GetUtcNow().UtcDateTime).Value;
        if (tour.ConfirmBooking(booking.Id).IsFailure || tour.CompleteBooking(booking.Id).IsFailure)
        {
            throw new InvalidOperationException("The synthetic booking could not be prepared.");
        }

        harness.Tours.Add(tour);
        return booking;
    }
}
