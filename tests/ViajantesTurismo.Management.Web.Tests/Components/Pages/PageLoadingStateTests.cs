using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using BookingEdit = ViajantesTurismo.Management.Web.Components.Pages.Bookings.Edit;
using BookingDetails = ViajantesTurismo.Management.Web.Components.Pages.Bookings.Details;
using BookingIndex = ViajantesTurismo.Management.Web.Components.Pages.Bookings.Index;
using CustomerDetails = ViajantesTurismo.Management.Web.Components.Pages.Customers.Details;
using CustomerEdit = ViajantesTurismo.Management.Web.Components.Pages.Customers.Edit;
using CustomerIndex = ViajantesTurismo.Management.Web.Components.Pages.Customers.Index;
using TourIndex = ViajantesTurismo.Management.Web.Components.Pages.Tours.Index;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class PageLoadingStateTests : BunitContext
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly FakeCustomersApiClient _customers = new();
    private readonly FakeBookingsApiClient _bookings = new();
    private readonly FakeToursApiClient _tours = new();

    public PageLoadingStateTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton<ICountryService>(new FakeCountryService());
        Services.AddSingleton<IDocumentsApiClient>(new FakeDocumentsApiClient());
        Services.AddSingleton(HeldApi.Create<ICustomersApiClient>(_customers, _gate.Task));
        Services.AddSingleton(HeldApi.Create<IBookingsApiClient>(_bookings, _gate.Task));
        Services.AddSingleton(HeldApi.Create<IToursApiClient>(_tours, _gate.Task));
    }

    [Fact]
    public void The_customer_list_says_it_is_loading_until_the_first_page_arrives()
    {
        // Arrange
        // Act
        var cut = Render<CustomerIndex>();
        var whileLoading = cut.Markup;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        whileLoading.ShouldNotContain("No customers found", StringComparison.Ordinal);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("No customers found", StringComparison.Ordinal));
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Fact]
    public void The_tour_list_says_it_is_loading_until_the_first_page_arrives()
    {
        // Arrange
        _tours.AddTour(BuildTourDto(name: "Held Tour"));

        // Act
        var cut = Render<TourIndex>();
        var whileLoading = cut.Markup;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        whileLoading.ShouldNotContain("Held Tour", StringComparison.Ordinal);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Held Tour", StringComparison.Ordinal));
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Fact]
    public void The_booking_list_says_it_is_loading_until_the_first_page_arrives()
    {
        // Arrange
        _bookings.AddBooking(BuildBookingDto(tourName: "Held Tour"));

        // Act
        var cut = Render<BookingIndex>();
        var whileLoading = cut.Markup;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading bookings...", StringComparison.Ordinal);
        whileLoading.ShouldNotContain("Held Tour", StringComparison.Ordinal);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Held Tour", StringComparison.Ordinal));
        cut.Markup.ShouldNotContain("Loading bookings...", StringComparison.Ordinal);
    }

    [Fact]
    public void A_booking_history_says_it_is_loading_until_the_first_page_arrives()
    {
        // Arrange
        var tourId = Guid.NewGuid();
        _bookings.AddBooking(BuildBookingDto(tourId: tourId, customerName: "Held Customer"));

        // Act
        var cut = Render<BookingHistory>(parameters => parameters
            .Add(history => history.OwnerId, tourId)
            .Add(history => history.IsTourHistory, true));
        var whileLoading = cut.Markup;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading bookings...", StringComparison.Ordinal);
        whileLoading.ShouldNotContain("Held Customer", StringComparison.Ordinal);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Held Customer", StringComparison.Ordinal));
        cut.Markup.ShouldNotContain("Loading bookings...", StringComparison.Ordinal);
    }

    [Fact]
    public void Booking_details_say_they_are_loading_until_the_booking_arrives()
    {
        // Arrange
        var booking = BuildBookingDto(tourName: "Held Tour");
        _bookings.AddBooking(booking);

        // Act
        var cut = Render<BookingDetails>(parameters => parameters.Add(page => page.Id, booking.Id));
        var whileLoading = cut.Markup;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        whileLoading.ShouldNotContain("Held Tour", StringComparison.Ordinal);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Held Tour", StringComparison.Ordinal));
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Fact]
    public void The_booking_editor_says_it_is_loading_until_the_booking_arrives()
    {
        // Arrange
        var booking = BuildBookingDto(tourName: "Held Tour");
        _bookings.AddBooking(booking);

        // Act
        var cut = Render<BookingEdit>(parameters => parameters.Add(page => page.Id, booking.Id));
        var whileLoading = cut.Markup;
        var formsWhileLoading = cut.FindAll("form").Count;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        formsWhileLoading.ShouldBe(0);
        cut.WaitForAssertion(() => cut.FindAll("form").ShouldNotBeEmpty());
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Customer_pages_say_they_are_loading_until_the_customer_arrives(bool editing)
    {
        // Arrange
        var customerId = Guid.NewGuid();

        // Act
        var cut = editing
            ? (IRenderedComponent<Microsoft.AspNetCore.Components.IComponent>)Render<CustomerEdit>(parameters => parameters.Add(page => page.Id, customerId))
            : Render<CustomerDetails>(parameters => parameters.Add(page => page.Id, customerId));
        var whileLoading = cut.Markup;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        whileLoading.ShouldNotContain("not found", StringComparison.OrdinalIgnoreCase);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("not found", StringComparison.OrdinalIgnoreCase));
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }
}
