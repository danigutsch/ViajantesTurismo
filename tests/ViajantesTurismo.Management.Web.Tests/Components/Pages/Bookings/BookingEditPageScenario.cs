using SharedKernel.Blazor;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>The booking edit page over fake bookings and customers. The bUnit context owns its cleanup.</summary>
internal sealed class BookingEditPageScenario
{
    private const string HeadingOrAlertSelector = "h1, .alert";

    private readonly BunitContext _context;

    /// <summary>Registers the fakes in the context.</summary>
    public BookingEditPageScenario(BunitContext context)
    {
        _context = context;
        context.Services.AddSingleton<IUiFailureReporter>(Failures);
        context.Services.AddSingleton(TimeProvider.System);
        context.Services.AddSingleton<IBookingsApiClient>(Bookings);
        context.Services.AddSingleton<ICustomersApiClient>(Customers);
    }

    /// <summary>The stored bookings.</summary>
    public FakeBookingsApiClient Bookings { get; } = new();

    /// <summary>The stored customers.</summary>
    public FakeCustomersApiClient Customers { get; } = new();

    /// <summary>The unexpected failures that the page reported.</summary>
    public RecordingUiFailureReporter Failures { get; } = new();

    /// <summary>Stores the booking and returns it.</summary>
    public GetBookingDto Stored(GetBookingDto booking)
    {
        Bookings.AddBooking(booking);
        return booking;
    }

    /// <summary>Stores a double-room booking of Alice Principal with Bob Companion, who rides a regular bike.</summary>
    public (GetCustomerDto Principal, GetCustomerDto Companion, GetBookingDto Booking) StoredWithCompanion(
        BikeTypeDto? principalBikeType = null,
        decimal? totalPrice = null)
    {
        var principal = BuildCustomerDto(firstName: "Alice", lastName: "Principal");
        var companion = BuildCustomerDto(firstName: "Bob", lastName: "Companion");
        Customers.AddCustomer(principal);
        Customers.AddCustomer(companion);
        var booking = Stored(BuildBookingDto(
            customerId: principal.Id,
            companionId: companion.Id,
            companionName: "Bob Companion",
            companionBikeType: BikeTypeDto.Regular,
            roomType: RoomTypeDto.DoubleOccupancy,
            principalBikeType: principalBikeType,
            totalPrice: totalPrice));
        return (principal, companion, booking);
    }

    /// <summary>Renders the page of the booking and waits until the selector matches.</summary>
    public IRenderedComponent<Edit> Show(GetBookingDto booking, string selector = HeadingOrAlertSelector)
    {
        var cut = Render(booking.Id);
        cut.WaitForAssertion(() => cut.Find(selector));
        return cut;
    }

    /// <summary>Renders the page of the booking and awaits until the selector matches.</summary>
    public async Task<IRenderedComponent<Edit>> Open(GetBookingDto booking, string selector = "form")
    {
        var cut = Render(booking.Id);
        await cut.WaitForAssertionAsync(() => cut.Find(selector));
        return cut;
    }

    /// <summary>Renders the page of a booking identifier without waiting.</summary>
    public IRenderedComponent<Edit> Render(Guid bookingId) =>
        _context.Render<Edit>(parameters => parameters.Add(page => page.Id, bookingId));
}
