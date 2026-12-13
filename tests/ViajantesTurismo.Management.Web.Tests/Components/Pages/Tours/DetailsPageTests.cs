using BookingFormModel = ViajantesTurismo.Management.Web.Components.Pages.Bookings.BookingFormModel;
using SharedKernel.Testing;
using System.Globalization;
using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Management.Web.Components.Pages.Tours;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

[TestScope(TestScope.Component)]
public class DetailsPageTests : BunitContext
{
    private readonly FakeBookingsApiClient _fakeBookingsApi;
    private readonly FakeCustomersApiClient _fakeCustomersApi;
    private readonly FakeToursApiClient _fakeToursApi;

    public DetailsPageTests()
    {
        Services.AddSingleton(TimeProvider.System);
        _fakeBookingsApi = new FakeBookingsApiClient();
        _fakeCustomersApi = new FakeCustomersApiClient();
        _fakeToursApi = new FakeToursApiClient();

        Services.AddSingleton<IToursApiClient>(_fakeToursApi);
        Services.AddSingleton<IBookingsApiClient>(_fakeBookingsApi);
        Services.AddSingleton<ICustomersApiClient>(_fakeCustomersApi);
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
    }

    [Fact]
    public void Changing_the_booking_history_owner_refreshes_the_tour_and_its_history()
    {
        // Arrange
        JSInterop.Mode = JSRuntimeMode.Loose;
        var first = BuildTourDto(name: "First History Tour");
        var second = BuildTourDto(name: "Second History Tour");
        var firstBooking = BuildBookingDto(tourId: first.Id);
        var secondBooking = BuildBookingDto(tourId: second.Id);
        _fakeToursApi.AddTours([first, second]);
        _fakeBookingsApi.AddBooking(firstBooking);
        _fakeBookingsApi.AddBooking(secondBooking);
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, first.Id));
        cut.WaitForElement($"a[href='/bookings/{firstBooking.Id}']");

        // Act
        cut.Render(parameters => parameters.Add(page => page.Id, second.Id));

        // Assert
        cut.WaitForElement($"a[href='/bookings/{secondBooking.Id}']");
        cut.Markup.ShouldContain(second.Name, StringComparison.Ordinal);
        cut.Markup.ShouldNotContain(first.Name, StringComparison.Ordinal);
        cut.FindAll($"a[href='/bookings/{firstBooking.Id}']").ShouldBeEmpty();
    }

    [Fact]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public void Booking_creation_on_tour_details_keeps_the_route_tour_fixed()
    {
        // Arrange
        var tour = BuildTourDto(name: "Route Tour");
        var unrelatedTour = BuildTourDto(name: "Unrelated Tour");
        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);
        _fakeToursApi.AddTour(unrelatedTour);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, tour.Id));
        cut.WaitForElement("button:contains('Add Booking')").Click();

        // Assert
        var form = cut.Find("form");
        form.TextContent.ShouldContain(tour.Name, StringComparison.Ordinal);
        form.TextContent.ShouldNotContain(unrelatedTour.Name, StringComparison.Ordinal);
        _fakeToursApi.TourPageRequests.ShouldBeEmpty();
    }

    [Fact]
    public void Renders_tour_details_with_general_information()
    {
        // Arrange
        var tour = BuildTourDto();

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain(tour.Name, StringComparison.Ordinal));

        // Assert
        cut.Markup.ShouldContain(tour.Identifier, StringComparison.Ordinal);
        cut.Markup.ShouldContain(tour.Name, StringComparison.Ordinal);
        cut.Markup.ShouldContain(tour.StartDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), StringComparison.Ordinal);
        cut.Markup.ShouldContain(tour.EndDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), StringComparison.Ordinal);
        cut.Markup.ShouldContain(tour.Currency.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_tour_duration_in_days()
    {
        // Arrange
        var tour = BuildTourDto();
        var expectedDuration = tour.EndDate.DayNumber - tour.StartDate.DayNumber;

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain($"{expectedDuration} days", StringComparison.Ordinal));

        // Assert
        cut.Markup.ShouldContain($"{expectedDuration} days", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_pricing_information_with_real_currency()
    {
        // Arrange
        var tour = BuildTourDto(currency: "BRL");

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain(MoneyText.Of(1500.00m, "BRL"), StringComparison.Ordinal));

        // Assert
        cut.Markup.ShouldContain(MoneyText.Of(1500.00m, "BRL"), StringComparison.Ordinal); // Base Price
        cut.Markup.ShouldContain(MoneyText.Of(300.00m, "BRL"), StringComparison.Ordinal); // Single Room Supplement
        cut.Markup.ShouldContain(MoneyText.Of(100.00m, "BRL"), StringComparison.Ordinal); // Regular Bike
        cut.Markup.ShouldContain(MoneyText.Of(250.00m, "BRL"), StringComparison.Ordinal); // E-Bike
    }

    [Fact]
    public void Renders_pricing_information_with_euro_currency()
    {
        // Arrange
        var tour = BuildTourDto(currency: "EUR");

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain(MoneyText.Of(1500.00m, "EUR"), StringComparison.Ordinal));

        // Assert
        cut.Markup.ShouldContain(MoneyText.Of(1500.00m, "EUR"), StringComparison.Ordinal); // Base Price
        cut.Markup.ShouldContain(MoneyText.Of(300.00m, "EUR"), StringComparison.Ordinal); // Single Room Supplement
    }

    [Fact]
    public void Renders_pricing_information_with_usdollar_currency()
    {
        // Arrange
        var tour = BuildTourDto(currency: "USD");

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain(MoneyText.Of(1500.00m, "USD"), StringComparison.Ordinal));

        // Assert
        cut.Markup.ShouldContain(MoneyText.Of(1500.00m, "USD"), StringComparison.Ordinal); // Base Price
        cut.Markup.ShouldContain(MoneyText.Of(300.00m, "USD"), StringComparison.Ordinal); // Single Room Supplement
    }

    [Fact]
    public void Renders_capacity_information()
    {
        // Arrange
        var tour = BuildTourDto();

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain($"{tour.MinCustomers}", StringComparison.Ordinal));

        // Assert
        cut.Markup.ShouldContain($"{tour.MinCustomers}", StringComparison.Ordinal);
        cut.Markup.ShouldContain($"{tour.MaxCustomers}", StringComparison.Ordinal);
        cut.Markup.ShouldContain($"{tour.CurrentCustomerCount} / {tour.MaxCustomers} customers", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_available_spots_badge_when_tour_has_capacity()
    {
        // Arrange
        var tour = WithCapacityFacts(BuildTourDto() with
        {
            MinCustomers = 10,
            MaxCustomers = 30,
            CurrentCustomerCount = 15
        });

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Find("span.badge.bg-success"));

        // Assert
        var badge = cut.Find("span.badge.bg-success");
        badge.TextContent.ShouldContain("15 spots available", StringComparison.Ordinal);
    }

    [Fact]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public async Task Create_booking_validation_problem_withholds_unknown_and_hostile_server_text()
    {
        // Arrange
        const string Hostile = "<script>alert(1)</script> at Server.Internal.Handler() in /src/Secret.cs:line 42";
        var tour = BuildTourDto();
        var customer = BuildCustomerDto();
        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);
        _fakeCustomersApi.AddCustomer(customer);
        _fakeBookingsApi.SetCreateBookingOutcome(new HttpOutcome
        {
            Kind = HttpOutcomeKind.ValidationProblem,
            StatusCode = HttpStatusCode.BadRequest,
            ValidationErrors = new Dictionary<string, string[]>
            {
                ["internalRuleSet"] = [Hostile],
                [nameof(BookingFormModel.CustomerId)] = [Hostile]
            }
        });
        var cut = Render<Details>(parameters => parameters.Add(p => p.Id, tour.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("button:contains('Add Booking')"));
        await cut.InvokeAsync(() => cut.Find("button:contains('Add Booking')").Click());
        await cut.WaitForAssertionAsync(() => cut.FindComponent<BookingCreateForm>());
        var form = cut.FindComponent<BookingCreateForm>();
        form.Instance.Model.CustomerId = customer.Id;
        form.Instance.Model.PrincipalBikeType = BikeTypeDto.Regular;

        // Act
        await cut.InvokeAsync(() => form.Find("form").Submit());

        // Assert
        await cut.WaitForAssertionAsync(() =>
        {
            cut.Markup.ShouldContain("Failed to create booking. Please try again.", StringComparison.Ordinal);
            cut.Markup.ShouldContain("This value is not valid. Check it and try again.", StringComparison.Ordinal);
        });
        cut.Markup.ShouldNotContain("alert(1)", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Secret.cs", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ApiProblemCodes.ConcurrencyConflict, "We couldn't create the booking, because the tour changed at the same time. Nothing was saved. Try again.")]
    [InlineData("conflict", "We couldn't create the booking, because the tour or a traveler does not allow it. The tour can be full or retired, or a traveler's data can have been erased. Check the tour and the travelers before you try again.")]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public async Task A_conflict_of_a_new_booking_says_whether_to_try_again_or_to_check_the_tour_and_keeps_the_form(string code, string expected)
    {
        // Arrange
        var tour = BuildTourDto();
        var customer = BuildCustomerDto();
        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);
        _fakeCustomersApi.AddCustomer(customer);
        _fakeBookingsApi.SetCreateBookingOutcome(ConflictOutcomes.Create(code));

        var cut = Render<Details>(parameters => parameters.Add(p => p.Id, tour.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("button:contains('Add Booking')"));

        // Act
        await cut.InvokeAsync(() => cut.Find("button:contains('Add Booking')").Click());
        await cut.WaitForAssertionAsync(() => cut.FindComponent<BookingCreateForm>());

        var form = cut.FindComponent<BookingCreateForm>();
        form.Instance.Model.CustomerId = customer.Id;
        form.Instance.Model.PrincipalBikeType = BikeTypeDto.Regular;
        await cut.InvokeAsync(() => form.Find("form").Submit());

        // Assert
        await cut.WaitForAssertionAsync(() =>
        {
            cut.Markup.ShouldContain(expected, StringComparison.Ordinal);
            cut.Markup.ShouldContain("Create New Booking", StringComparison.Ordinal);
        });
    }

    [Fact]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public async Task Create_booking_success_shows_confirmation_and_closes_form()
    {
        // Arrange
        JSInterop.Mode = JSRuntimeMode.Loose;
        var tour = BuildTourDto();
        var customer = BuildCustomerDto();
        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);
        _fakeCustomersApi.AddCustomer(customer);

        var cut = Render<Details>(parameters => parameters.Add(p => p.Id, tour.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("button:contains('Add Booking')"));

        // Act
        await cut.InvokeAsync(() => cut.Find("button:contains('Add Booking')").Click());
        await cut.WaitForAssertionAsync(() => cut.FindComponent<BookingCreateForm>());

        var form = cut.FindComponent<BookingCreateForm>();
        form.Instance.Model.CustomerId = customer.Id;
        form.Instance.Model.PrincipalBikeType = BikeTypeDto.Regular;
        await cut.InvokeAsync(() => form.Find("form").Submit());

        // Assert
        await cut.WaitForAssertionAsync(() =>
        {
            cut.Markup.ShouldContain("Booking created successfully.", StringComparison.Ordinal);
            cut.Markup.ShouldNotContain("Create New Booking", StringComparison.Ordinal);
            cut.Markup.ShouldNotContain("No bookings found.", StringComparison.Ordinal);
        });
        _fakeBookingsApi.HistoryRequests.ShouldBe(Enumerable.Repeat((tour.Id, true, 1, BookingPageSort.Default, false), 2));
    }

    [Fact]
    public void Renders_fully_booked_badge_when_at_max_capacity()
    {
        // Arrange
        var tour = WithCapacityFacts(BuildTourDto() with
        {
            MaxCustomers = 30,
            CurrentCustomerCount = 30
        });

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Find("span.badge.bg-danger"));

        // Assert
        var badge = cut.Find("span.badge.bg-danger");
        badge.TextContent.ShouldContain("Fully Booked", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_below_minimum_badge_when_under_mincustomers()
    {
        // Arrange
        var tour = WithCapacityFacts(BuildTourDto() with
        {
            MinCustomers = 10,
            MaxCustomers = 30,
            CurrentCustomerCount = 5
        });

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Find("span.badge.bg-warning"));

        // Assert
        var badge = cut.Find("span.badge.bg-warning");
        badge.TextContent.ShouldContain("Below Minimum", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_included_services_when_available()
    {
        // Arrange
        var tour = BuildTourDto() with
        {
            IncludedServices = new List<string>
            {
                "Breakfast",
                "Lunch",
                "Bike rental",
                "Tour guide"
            }
        };

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Included Services", StringComparison.Ordinal));

        // Assert
        cut.Markup.ShouldContain("Included Services", StringComparison.Ordinal);
        var serviceItems = cut.FindAll("ul.list-group > li.list-group-item");
        serviceItems.Count.ShouldBe(4);
        serviceItems[0].TextContent.ShouldContain("Breakfast", StringComparison.Ordinal);
        serviceItems[1].TextContent.ShouldContain("Lunch", StringComparison.Ordinal);
        serviceItems[2].TextContent.ShouldContain("Bike rental", StringComparison.Ordinal);
        serviceItems[3].TextContent.ShouldContain("Tour guide", StringComparison.Ordinal);
    }

    [Fact]
    public void Does_not_render_services_section_when_empty()
    {
        // Arrange
        var tour = BuildTourDto(
            includedServices: new List<string>()
        );

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Find(".card-header h3"));

        // Assert
        cut.Markup.ShouldNotContain("Included Services", StringComparison.Ordinal);
        cut.FindAll("ul.list-group").ShouldBeEmpty();
    }

    [Fact]
    public void Renders_edit_tour_link()
    {
        // Arrange
        var tour = BuildTourDto();

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Find("a.btn.btn-primary"));

        // Assert
        var editLink = cut.Find("a.btn.btn-primary");
        editLink.GetAttribute("href").ShouldBe($"/edittour/{tour.Id}");
        editLink.TextContent.ShouldContain("Edit Tour", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_back_to_list_link()
    {
        // Arrange
        var tour = BuildTourDto();

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.FindAll("a.btn.btn-secondary"));

        // Assert
        var backLinks = cut.FindAll("a.btn.btn-secondary");
        backLinks.ShouldContain(link => link.GetAttribute("href") == "/tours");
    }

    [Fact]
    public void Renders_page_title()
    {
        // Arrange
        var tour = BuildTourDto();

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Find("h1"));

        // Assert
        var pageTitle = cut.Find("h1");
        pageTitle.TextContent.ShouldBe("Tour Details");
    }

    [Fact]
    public void Renders_tour_name_in_card_header()
    {
        // Arrange
        var tour = BuildTourDto(name: "Amazing Bike Tour 2024");

        TourDetailsPageTestsHelper.SetupSuccessfulTourLoad(_fakeToursApi, tour);

        // Act
        var cut = Render<Details>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        cut.WaitForAssertion(() => cut.Find(".card-header h3"));

        // Assert
        var cardHeader = cut.Find(".card-header h3");
        cardHeader.TextContent.ShouldBe("Amazing Bike Tour 2024");
    }

    [Fact]
    public void Transport_failure_while_loading_shows_a_safe_error_message()
    {
        // Arrange
        _fakeToursApi.SetGetTourByIdOutcome(FakeApiClientOutcomes.TransportFailure<GetTourDto>());

        // Act
        var cut = Render<Details>(parameters => parameters.Add(p => p.Id, Guid.NewGuid()));

        // Assert
        cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.ShouldBe("The tour could not be loaded."));
    }
}
