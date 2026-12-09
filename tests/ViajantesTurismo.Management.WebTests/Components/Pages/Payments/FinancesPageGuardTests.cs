using System.Text.Json;
using Microsoft.AspNetCore.Components.Web;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Payments;

namespace ViajantesTurismo.Management.WebTests.Components.Pages.Payments;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class FinancesPageGuardTests : BunitContext
{
    private const string Refresh = "Refresh";
    private readonly FakeBookingsApiClient _bookings = new();
    private readonly GatedBookingsApiClient _gatedBookings;

    public FinancesPageGuardTests()
    {
        _gatedBookings = new GatedBookingsApiClient(_bookings);
        Services.AddSingleton<PaymentPageHttpScenario>();
        Services.AddSingleton(provider => new PaymentProjectionResponseGate(provider.GetRequiredService<PaymentPageHttpScenario>().Transport));
        Services.AddSingleton(provider => new HttpClient(provider.GetRequiredService<PaymentProjectionResponseGate>(), disposeHandler: false) { BaseAddress = new Uri("https://payments.example.test") });
        Services.AddSingleton<IBookingsApiClient>(_gatedBookings);
        Services.AddSingleton<IBookingPaymentsApiClient>(provider => new BookingPaymentsApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton<IStaffDirectoryApiClient>(provider => new StaffDirectoryApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton(TimeProvider.System);
        var authorization = AddAuthorization();
        authorization.SetAuthorized("owner");
        authorization.SetRoles("Admin");
    }

    private PaymentPageHttpScenario Handler => Services.GetRequiredService<PaymentPageHttpScenario>();
    private PaymentProjectionResponseGate ProjectionGate => Services.GetRequiredService<PaymentProjectionResponseGate>();

    [Fact]
    public async Task An_approval_chosen_while_the_history_reloads_opens_no_confirmation()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var booking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        Handler.FinancialHistory = PaymentPageData.History;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Approve terms").ShouldNotBeEmpty());
        var refresh = PaymentPageAuthentication.ReviewButtons(page, Refresh).ShouldHaveSingleItem();
        var confirmationsWhileLoading = -1;
        ProjectionGate.HoldNext("/finances/projection", string.Empty);

        // Act
        await ProjectionGate.CompleteAfter(() => refresh.ClickAsync(new MouseEventArgs()), () =>
        {
            page.WaitForAssertion(() => page.Find("[role=status]").TextContent.ShouldContain("Loading financial history", StringComparison.Ordinal));
            PaymentPageAuthentication.ReviewButtons(page, "Approve terms")[0].Click();
            confirmationsWhileLoading = page.FindAll("#financial-confirm").Count;
        }, ct);

        // Assert
        confirmationsWhileLoading.ShouldBe(0);
        page.WaitForAssertion(() => page.FindAll("[role=status]").ShouldBeEmpty());
        page.FindAll("#financial-confirm").ShouldBeEmpty();
        Handler.Keys.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_refresh_answered_after_switching_booking_keeps_the_new_bookings_history()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var booking = BuildBookingDto(currency: "EUR");
        var otherBooking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        _bookings.AddBooking(otherBooking);
        Handler.FinancialHistory = PaymentPageData.HistoryWithReceipts(booking.Id, 3);
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.FindAll("h3").Count.ShouldBe(3));
        var refresh = PaymentPageAuthentication.ReviewButtons(page, Refresh).ShouldHaveSingleItem();
        ProjectionGate.HoldNext("/finances/projection", string.Empty);

        // Act
        await ProjectionGate.CompleteAfter(() => refresh.ClickAsync(new MouseEventArgs()), () =>
        {
            Handler.FinancialHistory = PaymentPageData.HistoryWithReceipts(otherBooking.Id, 2);
            page.Render(parameters => parameters.Add(value => value.BookingId, otherBooking.Id));
            page.WaitForAssertion(() => page.FindAll("h3").Count.ShouldBe(2));
        }, ct);

        // Assert
        page.FindAll("h3").Count.ShouldBe(2);
        page.FindAll("[role=alert]").ShouldBeEmpty();
        page.FindAll("[role=status]").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_booking_read_answered_after_switching_booking_keeps_the_new_bookings_history()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var booking = BuildBookingDto(currency: "BRL");
        var otherBooking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        _bookings.AddBooking(otherBooking);
        Handler.FinancialHistory = PaymentPageData.HistoryWithReceipts(otherBooking.Id, 2);
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.Markup.ShouldContain("Payment obligations require a tour priced in EUR.", StringComparison.Ordinal));
        var refresh = PaymentPageAuthentication.ReviewButtons(page, Refresh).ShouldHaveSingleItem();
        var started = _gatedBookings.HoldNextRead();
        var pending = refresh.ClickAsync(new MouseEventArgs());
        await started.WaitAsync(TimeSpan.FromSeconds(5), ct);
        page.Render(parameters => parameters.Add(value => value.BookingId, otherBooking.Id));
        page.WaitForAssertion(() => page.FindAll("h3").Count.ShouldBe(2));

        // Act
        _gatedBookings.Release();
        await pending;

        // Assert
        page.FindAll("h3").Count.ShouldBe(2);
        page.Markup.ShouldNotContain("Payment obligations require a tour priced in EUR.", StringComparison.Ordinal);
        page.FindAll("[role=alert]").ShouldBeEmpty();
    }

    [Fact]
    public void Sensitive_evidence_is_not_requested_while_the_booking_has_no_financial_history()
    {
        // Arrange
        var booking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        Handler.ReadStatus = System.Net.HttpStatusCode.NotFound;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.Find("#schedule-obligation"));
        var readsBefore = Handler.Transport.Requests.Count;

        // Act
        PaymentPageAuthentication.ReviewButtons(page, "View sensitive evidence references (audited)").ShouldHaveSingleItem().Click();

        // Assert
        Handler.Transport.Requests.Count.ShouldBe(readsBefore);
        page.FindAll("[role=alert]").ShouldBeEmpty();
        page.FindAll("[role=status]").ShouldBeEmpty();
    }

    [Fact]
    public void A_receipt_with_a_bank_settlement_instant_sends_it_as_UTC()
    {
        // Arrange
        var booking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        Handler.FinancialHistory = PaymentPageData.History;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.Find("#receipt-gross"));
        page.Find("#receipt-gross").Change("100");
        page.Find("#receipt-date").Change("2030-01-05");
        page.Find("#receipt-time").Change("2030-01-05T12:30:00");

        // Act
        PaymentPageAuthentication.ReviewButtons(page, "Record pending receipt").ShouldHaveSingleItem().Click();

        // Assert
        page.WaitForAssertion(() => Handler.Keys.Count.ShouldBe(1));
        using var payload = JsonDocument.Parse(Handler.Payloads[0]);
        payload.RootElement.GetProperty("settledAt").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2030, 1, 5, 12, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void A_refund_whose_attestation_was_withdrawn_is_not_saved()
    {
        // Arrange
        var booking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        Handler.FinancialHistory = PaymentPageData.History;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.Find("#refund-actual"));
        var attestation = page.FindAll("label").ShouldHaveSingleItem(item => item.TextContent.Contains("I checked evidence", StringComparison.Ordinal)).QuerySelector("input").ShouldNotBeNull();
        attestation.Change(true);
        var save = PaymentPageAuthentication.ReviewButtons(page, "Save unapproved refund record").ShouldHaveSingleItem();
        page.FindAll("label").ShouldHaveSingleItem(item => item.TextContent.Contains("I checked evidence", StringComparison.Ordinal)).QuerySelector("input").ShouldNotBeNull().Change(false);

        // Act
        save.Click();

        // Assert
        PaymentPageAuthentication.ReviewButtons(page, "Save unapproved refund record").ShouldHaveSingleItem().HasAttribute("disabled").ShouldBeTrue();
        Handler.Keys.ShouldBeEmpty();
    }

    [Fact]
    public void A_confirmation_that_was_unticked_before_the_click_arrives_submits_nothing()
    {
        // Arrange
        var booking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        Handler.FinancialHistory = PaymentPageData.History;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Approve terms").ShouldNotBeEmpty());
        PaymentPageAuthentication.ReviewButtons(page, "Approve terms")[0].Click();
        page.Find("section[aria-labelledby='financial-confirm'] input[type=checkbox]").Change(true);
        var confirm = PaymentPageAuthentication.ReviewButtons(page, "Confirm schedule").ShouldHaveSingleItem();
        page.Find("section[aria-labelledby='financial-confirm'] input[type=checkbox]").Change(false);

        // Act
        confirm.Click();

        // Assert
        Handler.Keys.ShouldBeEmpty();
        page.FindAll("#financial-confirm").Count.ShouldBe(1);
    }

    [Fact]
    public void A_second_save_while_the_first_outcome_is_unknown_sends_nothing_more()
    {
        // Arrange
        var booking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        Handler.FinancialHistory = PaymentPageData.History;
        Handler.FailNextSubmission = true;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.Find("#receipt-gross"));
        var record = PaymentPageAuthentication.ReviewButtons(page, "Record pending receipt").ShouldHaveSingleItem();
        record.Click();
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Retry same submission").Count.ShouldBe(1));

        // Act
        record.Click();

        // Assert
        Handler.Keys.Count.ShouldBe(1);
        PaymentPageAuthentication.ReviewButtons(page, "Retry same submission").Count.ShouldBe(1);
    }

    [Fact]
    public async Task Sensitive_evidence_requested_while_the_history_reloads_is_not_read()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var booking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        Handler.FinancialHistory = PaymentPageData.History;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Approve terms").ShouldNotBeEmpty());
        var refresh = PaymentPageAuthentication.ReviewButtons(page, Refresh).ShouldHaveSingleItem();
        var evidence = PaymentPageAuthentication.ReviewButtons(page, "View quote evidence references (audited)").ShouldHaveSingleItem();
        ProjectionGate.HoldNext("/finances/projection", string.Empty);

        // Act
        await ProjectionGate.CompleteAfter(() => refresh.ClickAsync(new MouseEventArgs()), () =>
        {
            page.WaitForAssertion(() => page.Find("[role=status]").TextContent.ShouldContain("Loading financial history", StringComparison.Ordinal));
            evidence.Click();
        }, ct);

        // Assert
        page.WaitForAssertion(() => page.FindAll("[role=status]").ShouldBeEmpty());
        Handler.Transport.Requests.ShouldNotContain(request => request.Message.RequestUri!.AbsolutePath.EndsWith("/details", StringComparison.Ordinal));
        page.FindAll("[role=alert]").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_confirmation_clicked_while_the_history_reloads_submits_nothing()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var booking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        Handler.FinancialHistory = PaymentPageData.History;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Approve terms").ShouldNotBeEmpty());
        await PaymentPageAuthentication.ReviewButtons(page, "Approve terms")[0].ClickAsync(new MouseEventArgs());
        await page.Find("section[aria-labelledby='financial-confirm'] input[type=checkbox]").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true });
        var confirm = PaymentPageAuthentication.ReviewButtons(page, "Confirm schedule").ShouldHaveSingleItem();
        var refresh = PaymentPageAuthentication.ReviewButtons(page, Refresh).ShouldHaveSingleItem();
        ProjectionGate.HoldNext("/finances/projection", string.Empty);

        // Act
        await ProjectionGate.CompleteAfter(() => refresh.ClickAsync(new MouseEventArgs()), () =>
        {
            page.WaitForAssertion(() => page.Find("[role=status]").TextContent.ShouldContain("Loading financial history", StringComparison.Ordinal));
            confirm.Click();
        }, ct);

        // Assert
        page.WaitForAssertion(() => page.FindAll("[role=status]").ShouldBeEmpty());
        Handler.Keys.ShouldBeEmpty();
        page.FindAll("#financial-confirm").Count.ShouldBe(1);
    }

    [Fact]
    public void Closed_records_offer_no_further_action_and_show_each_requested_change()
    {
        // Arrange
        var booking = BuildBookingDto(currency: "EUR");
        _bookings.AddBooking(booking);
        Handler.FinancialHistory = FinancesHistoryTestData.Closed();

        // Act
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.Markup.ShouldContain("Refund records", StringComparison.Ordinal));

        // Assert
        page.FindAll("strong").Count(item => item.TextContent.StartsWith("Attention requested", StringComparison.Ordinal)).ShouldBe(4);
        PaymentPageAuthentication.ReviewButtons(page, "Withdraw approval").Count.ShouldBe(2);
        PaymentPageAuthentication.ReviewButtons(page, "Reverse erroneous receipt").Count.ShouldBe(1);
        PaymentPageAuthentication.ReviewButtons(page, "Correct erroneous refund record").ShouldBeEmpty();
        page.Markup.ShouldContain($"{FinancesHistoryTestData.WithdrawnQuoteId}: 5 BRL/EUR", StringComparison.Ordinal);
    }
}
