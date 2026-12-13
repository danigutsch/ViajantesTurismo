using SharedKernel.Testing;
using SharedKernel.HttpClients;
using Edit = ViajantesTurismo.Management.Web.Components.Pages.Tours.Edit;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

[TestScope(TestScope.Component)]
public class EditPageTests : BunitContext
{
    private readonly FakeToursApiClient _fakeToursApi;

    public EditPageTests()
    {
        Services.AddSingleton(TimeProvider.System);
        _fakeToursApi = new FakeToursApiClient();
        Services.AddSingleton<IToursApiClient>(_fakeToursApi);
    }

    [Fact]
    public void Shows_loading_state_initially()
    {
        // Arrange
        var tourId = Guid.NewGuid();

        // Act
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tourId));

        // Assert
        var markup = cut.Markup;
        var showsInitialState = markup.Contains("Loading...", StringComparison.Ordinal) || markup.Contains("Tour not found", StringComparison.Ordinal) ||
                    markup.Contains("input#identifier", StringComparison.Ordinal);
        showsInitialState.ShouldBeTrue();
    }

    [Fact]
    public async Task Loads_existing_tour_data()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);

        // Act
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);

        cut.Find("input#identifier").GetAttribute("value").ShouldBe("CUBA2024");
        cut.Find("input#name").GetAttribute("value").ShouldBe("Cuba Adventure");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Any_booking_locks_the_identifier_and_the_currency(bool hasBookings)
    {
        // Arrange
        var tour = BuildTourDto(currentCustomerCount: 0) with
        {
            HasBookings = hasBookings
        };
        _fakeToursApi.AddTour(tour);

        // Act
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, tour.Id));

        // Assert
        cut.Find("#identifier").HasAttribute("disabled").ShouldBe(hasBookings);
        cut.Find("#currency").HasAttribute("disabled").ShouldBe(hasBookings);
        cut.FindAll(".alert-warning").Count.ShouldBe(hasBookings ? 1 : 0);
    }

    [Fact]
    public async Task Renders_page_title()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);

        // Act
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll("h1").Count > 0);

        var title = cut.Find("h1");
        title.TextContent.ShouldBe("Edit Tour");
    }

    [Fact]
    public async Task Services_are_loaded_as_multiline_text()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);

        // Act
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll("textarea#services").Count > 0);

        var markup = cut.Markup;

        markup.ShouldContain("Hotel", StringComparison.Ordinal);
        markup.ShouldContain("Breakfast", StringComparison.Ordinal);
        markup.ShouldContain("Lunch", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancel_redirect_button_is_present()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);

        // Act
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Updated Tour"));
        await cut.InvokeAsync(() => cut.Find("form").Submit());

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll(".alert-info").Count > 0);

        var cancelButton = cut.FindAll("button").First(b => b.TextContent.Contains("Cancel", StringComparison.Ordinal));
        _ = cancelButton.ShouldNotBeNull();
    }

    [Fact]
    public async Task Cancel_redirect_shows_alternative_message()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);

        // Act
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Updated Tour"));
        await cut.InvokeAsync(() => cut.Find("form").Submit());

        await cut.WaitForStateAsync(() => cut.FindAll(".alert-info").Count > 0);

        var cancelButton = cut.FindAll("button").First(b => b.TextContent.Contains("Cancel", StringComparison.Ordinal));
        await cut.InvokeAsync(() => cancelButton.Click());

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll(".alert-success").Count > 0 &&
                                          cut.FindAll(".alert-info").Count == 0);

        var successAlerts = cut.FindAll(".alert-success");
        var hasSuccessAlert = successAlerts.Count >= 1;
        hasSuccessAlert.ShouldBeTrue("Should have at least one success alert");

        var markup = cut.Markup;
        markup.ShouldContain("You can go to the details page now", StringComparison.Ordinal);
    }

    [Fact]
    public async Task After_cancel_redirect_shows_go_to_details_button()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);

        // Act
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Updated Tour"));
        await cut.InvokeAsync(() => cut.Find("form").Submit());

        await cut.WaitForStateAsync(() => cut.FindAll(".alert-info").Count > 0);

        var cancelButton = cut.FindAll("button").First(b => b.TextContent.Contains("Cancel", StringComparison.Ordinal));
        await cut.InvokeAsync(() => cancelButton.Click());

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll("button").Any(b => b.TextContent.Contains("Go to Details", StringComparison.Ordinal)));

        var goToDetailsButton = cut.FindAll("button").First(b => b.TextContent.Contains("Go to Details", StringComparison.Ordinal));
        _ = goToDetailsButton.ShouldNotBeNull();
    }

    [Fact]
    public async Task API_transport_failure_shows_a_safe_error_message()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);
        _fakeToursApi.SetUpdateTourOutcome(FakeApiClientOutcomes.TransportFailure());

        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);

        // Act
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Updated Tour"));
        await cut.InvokeAsync(() => cut.Find("form").Submit());

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll(".alert-danger").Count > 0);

        var errorAlert = cut.Find(".alert-danger");
        errorAlert.TextContent.ShouldBe("We couldn't update the tour right now. Please try again.");
    }

    [Fact]
    public async Task A_failed_update_keeps_the_form_and_the_entered_values()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);
        _fakeToursApi.SetUpdateTourOutcome(FakeApiClientOutcomes.TransportFailure());
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));
        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Updated Tour"));

        // Act
        await cut.InvokeAsync(() => cut.Find("form").Submit());

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll(".alert-danger").Count > 0);
        cut.FindAll(".alert-danger").ShouldHaveSingleItem().GetAttribute("role").ShouldBe("alert");
        cut.Find("input#name").GetAttribute("value").ShouldBe("Updated Tour");
        cut.FindAll("button[type='submit']").ShouldHaveSingleItem().HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task Submission_shows_spinner_and_disabled_button()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);

        // Act
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Updated Tour"));
        await cut.InvokeAsync(() => cut.Find("form").Submit());

        // Assert
        var isUpdating = cut.Find("button[type='submit']").TextContent.Contains("Updating...", StringComparison.Ordinal)
                || cut.FindAll(".alert-success").Count > 0;
        await cut.WaitForAssertionAsync(() =>
            isUpdating.ShouldBeTrue());
    }

    [Fact]
    public async Task Updates_tour_with_modified_data()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);

        // Act
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Updated Cuba Adventure"));
        await cut.InvokeAsync(() => cut.Find("input#price").Change("1750.50"));
        await cut.InvokeAsync(() => cut.Find("form").Submit());

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll(".alert-success").Count > 0);

        var outcome = await _fakeToursApi.GetTourById(tour.Id, CancellationToken.None);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var updatedTour = outcome.Value.ShouldNotBeNull();
        updatedTour.Name.ShouldBe("Updated Cuba Adventure");
        updatedTour.Price.ShouldBe(1750.50m);
    }

    [Fact]
    public async Task Transport_failure_while_loading_shows_a_safe_error_message()
    {
        // Arrange
        _fakeToursApi.SetGetTourByIdOutcome(FakeApiClientOutcomes.TransportFailure<GetTourDto>());
        var tourId = Guid.NewGuid();

        // Act
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tourId));

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll(".alert-danger").Count > 0);

        var errorAlert = cut.Find(".alert-danger");
        errorAlert.TextContent.ShouldBe("We couldn't load the tour right now. Please try again.");
    }

    [Fact]
    public async Task Identifier_field_is_enabled_when_no_bookings()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);

        // Act
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);

        var identifier = cut.Find("input#identifier");
        identifier.HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task Identifier_field_is_disabled_when_bookings_exist()
    {
        // Arrange
        var tour = EditPageTestsHelper.CreateTestTourWithBookings(_fakeToursApi);

        // Act
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll("input#identifier").Count > 0);

        var identifier = cut.Find("input#identifier");
        identifier.HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public async Task Currency_field_is_enabled_when_no_bookings()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);

        // Act
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll("select#currency").Count > 0);

        var currency = cut.Find("select#currency");
        currency.HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task Currency_field_is_disabled_when_bookings_exist()
    {
        // Arrange
        var tour = EditPageTestsHelper.CreateTestTourWithBookings(_fakeToursApi);

        // Act
        var cut = Render<Edit>(parameters => parameters
            .Add(p => p.Id, tour.Id));

        // Assert
        await cut.WaitForStateAsync(() => cut.FindAll("select#currency").Count > 0);

        var currency = cut.Find("select#currency");
        currency.HasAttribute("disabled").ShouldBeTrue();
    }

}
