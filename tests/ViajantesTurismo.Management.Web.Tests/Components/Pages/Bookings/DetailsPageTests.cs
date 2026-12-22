using SharedKernel.Blazor;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageTests : BunitContext
{
    private readonly FakeBookingsApiClient _fakeBookingsApi = new();
    private readonly FakeDocumentsApiClient _fakeDocumentsApi = new();
    private readonly RecordingUiFailureReporter _failures = new();

    public DetailsPageTests()
    {
        Services.AddSingleton<IUiFailureReporter>(_failures);
        Services.AddSingleton(TimeProvider.System);
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IBookingsApiClient>(_fakeBookingsApi);
        Services.AddSingleton<IDocumentsApiClient>(_fakeDocumentsApi);
    }

    [Fact]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public void API_failure_shows_a_sanitized_unavailable_message_instead_of_not_found()
    {
        // Arrange
        var bookingId = Guid.NewGuid();
        _fakeBookingsApi.SetGetBookingByIdException(new InvalidOperationException("connection string leaked"));

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, bookingId));
        cut.WaitForAssertion(() => cut.Find("[role='alert']"));

        // Assert
        var alert = cut.Find("[role='alert']");
        alert.TextContent.ShouldContain("We couldn't load the booking right now. Please try again.", StringComparison.Ordinal);
        alert.TextContent.ShouldNotContain("Booking not found.", StringComparison.Ordinal);
        alert.TextContent.ShouldNotContain("connection string leaked", StringComparison.Ordinal);
        _failures.Reports.ShouldBe([(nameof(InvalidOperationException), "bookings.details.load")]);
    }

    [Fact]
    public void Booking_found_shows_edit_booking_link()
    {
        // Arrange
        var booking = BuildBookingDto();
        _fakeBookingsApi.AddBooking(booking);

        // Act
        var cut = this.ShowBookingDetails(booking.Id);

        // Assert
        var editLink = cut.FindAll("a").FirstOrDefault(a => a.TextContent.Contains("Edit Booking", StringComparison.Ordinal));
        _ = editLink.ShouldNotBeNull();
        editLink.GetAttribute("href").ShouldBe($"/bookings/{booking.Id}/edit");
    }

    [Theory]
    [InlineData("BRL")]
    [InlineData("USD")]
    [InlineData("EUR")]
    public void Displays_booking_prices_and_payments_in_the_booking_currency(string currency)
    {
        // Arrange
        var booking = BuildBookingDto(
            currency: currency,
            totalPrice: 3250.50m,
            discountType: DiscountTypeDto.Absolute,
            discountAmount: 25.25m,
            amountPaid: 72.35m,
            remainingBalance: 180.45m);
        _fakeBookingsApi.AddBooking(booking);

        // Act
        var cut = this.ShowBookingDetails(booking.Id);

        // Assert
        var total = cut.DefinitionOf("Total Price");
        var discount = cut.DefinitionOf("Discount");
        var paid = cut.DefinitionOf("Amount Paid");
        var balance = cut.DefinitionOf("Remaining Balance");

        total.TextContent.Trim().ShouldBe(MoneyText.Of(booking.TotalPrice, currency));
        paid.TextContent.Trim().ShouldBe(MoneyText.Of(booking.AmountPaid, currency));
        balance.TextContent.Trim().ShouldBe(MoneyText.Of(booking.RemainingBalance, currency));
        discount.TextContent.Trim().ShouldBe(MoneyText.Of(booking.DiscountAmount, currency));
    }

    [Fact]
    public void Displays_percentage_discounts_as_percentages()
    {
        // Arrange
        var booking = BuildBookingDto(currency: "USD", discountType: DiscountTypeDto.Percentage, discountAmount: 25m);
        _fakeBookingsApi.AddBooking(booking);

        // Act
        var cut = this.ShowBookingDetails(booking.Id);

        // Assert
        var discount = cut.DefinitionOf("Discount");
        discount.TextContent.Trim().ShouldBe("25 %");
    }

    [Fact]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public void Booking_details_show_room_and_bike_selections_semantically()
    {
        // Arrange
        var booking = BuildBookingDto(
            companionId: Guid.NewGuid(),
            companionName: "Jane Smith",
            roomType: RoomTypeDto.DoubleOccupancy,
            principalBikeType: BikeTypeDto.EBike,
            companionBikeType: BikeTypeDto.Regular);
        _fakeBookingsApi.AddBooking(booking);

        // Act
        var cut = this.ShowBookingDetails(booking.Id);

        // Assert
        cut.DefinitionOf("Room Type").TextContent.ShouldContain("Double Occupancy", StringComparison.Ordinal);
        cut.DefinitionOf("Principal Bike").TextContent.ShouldContain("E-Bike", StringComparison.Ordinal);
        cut.DefinitionOf("Companion Bike").TextContent.ShouldContain("Regular", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(BookingStatusDto.Confirmed, true)]
    [InlineData(BookingStatusDto.Completed, true)]
    [InlineData(BookingStatusDto.Pending, false)]
    [InlineData(BookingStatusDto.Cancelled, false)]
    public void Contract_draft_action_matches_booking_eligibility_for_admin(BookingStatusDto bookingStatus, bool shouldShowAction)
    {
        // Arrange
        var booking = BuildBookingDto(status: bookingStatus);
        _fakeBookingsApi.AddBooking(booking);

        // Act
        var cut = this.ShowBookingDetails(booking.Id);

        // Assert
        var actionIsVisible = cut.FindAll("button").Any(button =>
            button.TextContent.Contains("Generate contract draft", StringComparison.Ordinal));
        actionIsVisible.ShouldBe(shouldShowAction);
    }

    [Fact]
    public async Task Generating_a_contract_draft_navigates_to_its_details_route()
    {
        // Arrange
        var booking = BuildBookingDto(status: BookingStatusDto.Confirmed);
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.DraftGenerated) with
        {
            BookingId = booking.Id
        };
        _fakeBookingsApi.AddBooking(booking);
        _fakeDocumentsApi.GeneratedDocument = document;
        var navigationManager = this.GetNavigationManager();
        navigationManager.NavigateTo($"/bookings/{booking.Id}");
        var cut = await this.OpenBookingDetails(booking.Id);

        // Act
        var generateButton = cut.GenerateContractDraftButton();
        await cut.InvokeAsync(() => generateButton.Click());

        // Assert
        navigationManager.Uri.ShouldBe($"http://localhost/documents/{document.Id}");
    }

    [Fact]
    public async Task Generation_failure_shows_an_alert_and_stays_on_the_booking()
    {
        // Arrange
        var booking = BuildBookingDto(status: BookingStatusDto.Confirmed);
        _fakeBookingsApi.AddBooking(booking);
        var navigationManager = this.GetNavigationManager();
        navigationManager.NavigateTo($"/bookings/{booking.Id}");
        var cut = await this.OpenBookingDetails(booking.Id);

        // Act
        var generateButton = cut.GenerateContractDraftButton();
        await cut.InvokeAsync(() => generateButton.Click());

        // Assert
        navigationManager.Uri.ShouldBe($"http://localhost/bookings/{booking.Id}");
        cut.Find("[role='alert']").TextContent.ShouldContain(
            "The contract draft could not be generated.",
            StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("No generated document was configured.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Retrying_contract_generation_reuses_the_same_idempotency_key()
    {
        // Arrange
        var booking = BuildBookingDto(status: BookingStatusDto.Confirmed);
        _fakeBookingsApi.AddBooking(booking);
        _fakeDocumentsApi.GenerateContractDraftException = new HttpRequestException("The connection closed before the answer.");
        var cut = await this.OpenBookingDetails(booking.Id);
        var generateButton = cut.GenerateContractDraftButton();

        // Act
        await cut.InvokeAsync(() => generateButton.Click());
        await cut.InvokeAsync(() => generateButton.Click());

        // Assert
        _fakeDocumentsApi.GenerationKeys.Count.ShouldBe(2);
        var key = _fakeDocumentsApi.GenerationKeys[0];
        Guid.TryParseExact(key, "N", out _).ShouldBeTrue();
        _fakeDocumentsApi.GenerationKeys[1].ShouldBe(key);
    }

    [Fact]
    public async Task A_new_generation_after_a_definitive_rejection_uses_a_new_idempotency_key()
    {
        // Arrange
        var booking = BuildBookingDto(status: BookingStatusDto.Confirmed);
        _fakeBookingsApi.AddBooking(booking);
        var cut = await this.OpenBookingDetails(booking.Id);
        var generateButton = cut.GenerateContractDraftButton();

        // Act
        await cut.InvokeAsync(() => generateButton.Click());
        await cut.InvokeAsync(() => generateButton.Click());

        // Assert
        _fakeDocumentsApi.GenerationKeys.Count.ShouldBe(2);
        _fakeDocumentsApi.GenerationKeys[1].ShouldNotBe(_fakeDocumentsApi.GenerationKeys[0]);
    }

    [Fact]
    public async Task A_new_generation_after_success_uses_a_new_idempotency_key()
    {
        // Arrange
        var booking = BuildBookingDto(status: BookingStatusDto.Confirmed);
        _fakeBookingsApi.AddBooking(booking);
        _fakeDocumentsApi.GeneratedDocument = DocumentDetailsTestData.Create(DocumentStatusDto.DraftGenerated) with
        {
            BookingId = booking.Id
        };
        var cut = await this.OpenBookingDetails(booking.Id);
        var generateButton = cut.GenerateContractDraftButton();

        // Act
        await cut.InvokeAsync(() => generateButton.Click());
        await cut.InvokeAsync(() => generateButton.Click());

        // Assert
        _fakeDocumentsApi.GenerationKeys.Count.ShouldBe(2);
        _fakeDocumentsApi.GenerationKeys[1].ShouldNotBe(_fakeDocumentsApi.GenerationKeys[0]);
    }

    [Fact]
    public void Contract_draft_action_is_hidden_from_an_operator()
    {
        // Arrange
        using var context = new BunitContext();
        context.Services.AddSingleton(TimeProvider.System);
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("operator@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Operator");
        var bookingsApi = new FakeBookingsApiClient();
        var booking = BuildBookingDto(status: BookingStatusDto.Confirmed);
        bookingsApi.AddBooking(booking);
        context.Services.AddSingleton<IBookingsApiClient>(bookingsApi);
        context.Services.AddSingleton<IDocumentsApiClient>(new FakeDocumentsApiClient());
        context.Services.AddUiFailureReporting();

        // Act
        var cut = context.Render<Details>(parameters => parameters.Add(page => page.Id, booking.Id));
        cut.WaitForAssertion(() => cut.Find("h1"));

        // Assert
        cut.FindAll("button").ShouldNotContain(button =>
            button.TextContent.Contains("Generate contract draft", StringComparison.Ordinal));
    }

    [Fact]
    public void Transport_failure_while_loading_shows_a_safe_error_message()
    {
        // Arrange
        _fakeBookingsApi.SetGetBookingByIdOutcome(FakeApiClientOutcomes.TransportFailure<GetBookingDto>());

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, Guid.NewGuid()));

        // Assert
        cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.ShouldContain("We couldn't load the booking right now. Please try again.", StringComparison.Ordinal));
        _failures.Reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task Generation_exception_is_reported_and_shows_a_safe_alert()
    {
        // Arrange
        var booking = BuildBookingDto(status: BookingStatusDto.Confirmed);
        _fakeBookingsApi.AddBooking(booking);
        _fakeDocumentsApi.GenerateContractDraftException = new InvalidOperationException("contract template path leaked");
        var cut = await this.OpenBookingDetails(booking.Id);
        var generateButton = cut.GenerateContractDraftButton();

        // Act
        await cut.InvokeAsync(() => generateButton.Click());

        // Assert
        var alert = cut.Find("[role='alert']");
        alert.TextContent.ShouldContain("The contract draft could not be generated.", StringComparison.Ordinal);
        alert.TextContent.ShouldNotContain("template path leaked", StringComparison.Ordinal);
        _failures.Reports.ShouldBe([(nameof(InvalidOperationException), "bookings.details.contract-draft")]);
    }
}
