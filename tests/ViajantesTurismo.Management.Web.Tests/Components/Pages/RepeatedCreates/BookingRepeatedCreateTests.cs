using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using CustomerDetails = ViajantesTurismo.Management.Web.Components.Pages.Customers.Details;
using TourDetails = ViajantesTurismo.Management.Web.Components.Pages.Tours.Details;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Covers both create-booking forms when they are sent again after the reply to an earlier attempt was lost.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class BookingRepeatedCreateTests : BunitContext
{
    private const string NotSaved = "An earlier version of this booking was saved. Your latest changes are not saved.";

    private static readonly HttpOutcome ReplyLost = HttpOutcomeMapper.Status(HttpOutcomeKind.TransportFailure, HttpStatusCode.ServiceUnavailable);
    private static readonly HttpOutcome AlreadyExists = new()
    {
        Kind = HttpOutcomeKind.Conflict,
        StatusCode = HttpStatusCode.Conflict,
        Location = new Uri("/api/v1/bookings/existing", UriKind.Relative)
    };

    private readonly FakeToursApiClient tours = new();
    private readonly FakeBookingsApiClient bookings = new();
    private readonly FakeCustomersApiClient customers = new();
    private readonly GetTourDto tour = BuildTourDto();
    private readonly CustomerDetailsDto customer = BuildCustomerDetailsDto();

    public BookingRepeatedCreateTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton<IToursApiClient>(tours);
        Services.AddSingleton<IBookingsApiClient>(bookings);
        Services.AddSingleton<ICustomersApiClient>(customers);
        tours.AddTour(tour);
        customers.AddCustomerDetails(customer);
        customers.AddCustomer(BuildCustomerDto(id: customer.Id));
    }

    [Fact]
    public async Task A_booking_of_a_tour_sent_again_without_changes_is_reported_as_created()
    {
        // Arrange
        var cut = Render<TourDetails>(parameters => parameters.Add(page => page.Id, tour.Id));
        var form = await BookingRepeatedCreateActions.OpenTourForm(cut, customer.Id);
        bookings.SetCreateBookingOutcome(ReplyLost);
        await form.Find("form").SubmitAsync();
        bookings.SetCreateBookingOutcome(AlreadyExists);

        // Act
        await form.Find("form").SubmitAsync();

        // Assert
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Booking created successfully.", StringComparison.Ordinal));
        cut.FindAll("form").ShouldBeEmpty();
        bookings.GetBookingByIdCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_booking_of_a_tour_changed_before_it_is_sent_again_links_to_the_saved_booking()
    {
        // Arrange
        var cut = Render<TourDetails>(parameters => parameters.Add(page => page.Id, tour.Id));
        var form = await BookingRepeatedCreateActions.OpenTourForm(cut, customer.Id);
        var id = form.Instance.Model.NewBookingId;
        bookings.SetCreateBookingOutcome(ReplyLost);
        await form.Find("form").SubmitAsync();
        bookings.SetCreateBookingOutcome(AlreadyExists);
        bookings.AddBooking(BuildBookingDto(id: id, tourId: tour.Id, customerId: customer.Id));
        await form.Find("#notes").ChangeAsync("Window seat");

        // Act
        await form.Find("form").SubmitAsync();

        // Assert
        var notice = cut.Find(".alert-danger[role='alert']");
        notice.TextContent.ShouldContain(NotSaved, StringComparison.Ordinal);
        notice.QuerySelector("a").ShouldNotBeNull().GetAttribute("href").ShouldBe($"/bookings/{id}");
        notice.QuerySelector("a").ShouldNotBeNull().GetAttribute("target").ShouldBe("_blank");
        form.Find("#notes").GetAttribute("value").ShouldBe("Window seat");
        cut.Markup.ShouldNotContain("Booking created successfully.", StringComparison.Ordinal);
        cut.FindAll(".toast").ShouldHaveCount(1, "Only the first attempt, whose reply was lost, is a failure.");
    }

    [Fact]
    public async Task A_booking_of_a_customer_changed_before_it_is_sent_again_links_to_the_saved_booking()
    {
        // Arrange
        var cut = Render<CustomerDetails>(parameters => parameters.Add(page => page.Id, customer.Id));
        var form = await BookingRepeatedCreateActions.OpenCustomerForm(cut, tour.Id);
        var id = form.Instance.Model.NewBookingId;
        bookings.SetCreateBookingOutcome(ReplyLost);
        await form.Find("form").SubmitAsync();
        bookings.SetCreateBookingOutcome(AlreadyExists);
        await form.Find("#notes").ChangeAsync("Window seat");

        // Act
        await form.Find("form").SubmitAsync();

        // Assert
        var notice = cut.Find(".alert-danger[role='alert']");
        notice.TextContent.ShouldContain(NotSaved, StringComparison.Ordinal);
        notice.QuerySelector("a").ShouldNotBeNull().GetAttribute("href").ShouldBe($"/bookings/{id}");
        form.Find("#notes").GetAttribute("value").ShouldBe("Window seat");
        cut.Markup.ShouldNotContain("Booking created successfully.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_booking_is_reported_as_created_when_the_saved_booking_has_the_latest_values()
    {
        // Arrange
        var cut = Render<CustomerDetails>(parameters => parameters.Add(page => page.Id, customer.Id));
        var form = await BookingRepeatedCreateActions.OpenCustomerForm(cut, tour.Id);
        bookings.SetCreateBookingOutcome(ReplyLost);
        await form.Find("form").SubmitAsync();
        await form.Find("#notes").ChangeAsync("Window seat ");
        await form.Find("#discountType").ChangeAsync(DiscountTypeDto.Percentage.ToString());
        await form.Find("#discountAmount").ChangeAsync("10");
        await form.Find("#discountReason").ChangeAsync("Loyalty customer");
        bookings.SetCreateBookingOutcome(AlreadyExists);
        bookings.AddBooking(BuildBookingDto(
            id: form.Instance.Model.NewBookingId,
            tourId: tour.Id,
            customerId: customer.Id,
            discountType: DiscountTypeDto.Percentage,
            discountAmount: 10m,
            discountReason: "Loyalty customer",
            notes: "Window seat"));

        // Act
        await form.Find("form").SubmitAsync();

        // Assert
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Booking created successfully.", StringComparison.Ordinal));
        cut.FindAll("form").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_reopened_booking_form_starts_without_the_earlier_version()
    {
        // Arrange
        var cut = Render<CustomerDetails>(parameters => parameters.Add(page => page.Id, customer.Id));
        var form = await BookingRepeatedCreateActions.OpenCustomerForm(cut, tour.Id);
        bookings.SetCreateBookingOutcome(ReplyLost);
        await form.Find("form").SubmitAsync();
        bookings.SetCreateBookingOutcome(AlreadyExists);
        await form.Find("#notes").ChangeAsync("Window seat");
        await form.Find("form").SubmitAsync();

        // Act
        await cut.Find("button:contains('Cancel')").ClickAsync();
        await cut.Find("button:contains('Add Booking')").ClickAsync();

        // Assert
        cut.Markup.ShouldNotContain("An earlier version", StringComparison.Ordinal);
    }
}
