using ViajantesTurismo.Admin.Application.Bookings.CreateBooking;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.CreateBooking;

/// <summary>A stored tour that can be booked, with the create booking handler over in-memory fakes.</summary>
internal sealed class CreateBookingScenario
{
    private CreateBookingScenario(DateTimeOffset now)
    {
        Tour = EntityBuilders.BuildTour();
        Tours.Add(Tour);
        Clock = new FakeTimeProvider(now);
        Handler = new CreateBookingCommandHandler(Tours, Customers, UnitOfWork, Clock);
    }

    /// <summary>Gets the tour store.</summary>
    public FakeTourStore Tours { get; } = new();

    /// <summary>Gets the customer store.</summary>
    public FakeCustomerStore Customers { get; } = new();

    /// <summary>Gets the unit of work the handler saves through.</summary>
    public FakeUnitOfWork UnitOfWork { get; } = new();

    /// <summary>Gets the clock the handler reads.</summary>
    public FakeTimeProvider Clock
    {
        get;
    }

    /// <summary>Gets the stored tour.</summary>
    public Tour Tour
    {
        get;
    }

    /// <summary>Gets the handler under test.</summary>
    public CreateBookingCommandHandler Handler
    {
        get;
    }

    /// <summary>Creates a stored tour without bookings or customers.</summary>
    public static CreateBookingScenario WithTour() => new(DateTimeOffset.UnixEpoch);

    /// <summary>Creates a stored tour without bookings or customers, booked at the given instant.</summary>
    public static CreateBookingScenario WithTourAt(DateTimeOffset now) => new(now);

    /// <summary>Stores a new customer and returns it.</summary>
    public Customer AddCustomer()
    {
        var customer = EntityBuilders.BuildCustomer(null);
        Customers.Add(customer);
        return customer;
    }

    /// <summary>Creates a command that books the principal alone on the tour, without discount or notes.</summary>
    public CreateBookingCommand CommandFor(Guid principalCustomerId) =>
        new(Guid.CreateVersion7(), Tour.Id, principalCustomerId, BikeTypeDto.Regular,
            null, null, RoomTypeDto.DoubleOccupancy, DiscountTypeDto.None, 0m, null, null);
}
