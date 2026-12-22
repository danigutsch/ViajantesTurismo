using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application;

/// <summary>One stored tour over in-memory fakes, in a named booking state.</summary>
internal sealed class StoredTourScenario
{
    private Booking? _booking;

    private StoredTourScenario(Tour tour)
    {
        Tour = tour;
        Tours.AddExistingTour(tour);
    }

    /// <summary>Gets the store that holds the tour.</summary>
    public FakeTourStore Tours { get; } = new();

    /// <summary>Gets the stored tour.</summary>
    public Tour Tour
    {
        get;
    }

    /// <summary>Gets the tour's single booking.</summary>
    public Booking Booking => _booking ?? throw new InvalidOperationException("The tour has no booking.");

    /// <summary>Gets the unit of work handlers save through.</summary>
    public FakeUnitOfWork UnitOfWork { get; } = new();

    /// <summary>Creates a stored tour without bookings.</summary>
    public static StoredTourScenario WithoutBookings(TourOptions? options = null) => new(EntityBuilders.BuildTour(options));

    /// <summary>Creates a stored tour with one pending single-traveler booking.</summary>
    public static StoredTourScenario WithPendingBooking(SingleBookingOptions? options = null)
    {
        var scenario = WithoutBookings();
        var booked = BookingTestHelpers.AddSingleCustomerBooking(scenario.Tour, options);
        scenario._booking = booked.IsSuccess ? booked.Value : throw new InvalidOperationException("The booking was not added.");
        return scenario;
    }

    /// <summary>Creates a stored tour with one confirmed booking.</summary>
    public static StoredTourScenario WithConfirmedBooking()
    {
        var scenario = WithPendingBooking();
        return scenario.Tour.ConfirmBooking(scenario.Booking.Id).IsSuccess
            ? scenario
            : throw new InvalidOperationException("The booking was not confirmed.");
    }

    /// <summary>Creates a stored tour with one completed booking.</summary>
    public static StoredTourScenario WithCompletedBooking()
    {
        var scenario = WithConfirmedBooking();
        return scenario.Tour.CompleteBooking(scenario.Booking.Id).IsSuccess
            ? scenario
            : throw new InvalidOperationException("The booking was not completed.");
    }

    /// <summary>Creates a stored tour with one cancelled booking.</summary>
    public static StoredTourScenario WithCancelledBooking()
    {
        var scenario = WithPendingBooking();
        return scenario.Tour.CancelBooking(scenario.Booking.Id).IsSuccess
            ? scenario
            : throw new InvalidOperationException("The booking was not cancelled.");
    }
}
