using System.Net;
using System.Text.Json;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Payments;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class FinancesPageStateTests : BunitContext
{
    private readonly FakeBookingsApiClient bookings = new();

    public FinancesPageStateTests()
    {
        Services.AddSingleton<PaymentPageHttpScenario>();
        Services.AddSingleton(provider => new HttpClient(provider.GetRequiredService<PaymentPageHttpScenario>().Transport, disposeHandler: false) { BaseAddress = new Uri("https://payments.example.test") });
        Services.AddSingleton<IBookingsApiClient>(bookings);
        Services.AddSingleton<IBookingPaymentsApiClient>(provider => new BookingPaymentsApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton<IStaffDirectoryApiClient>(provider => new StaffDirectoryApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton(TimeProvider.System);
        var authorization = AddAuthorization();
        authorization.SetAuthorized("owner");
        authorization.SetRoles("Admin");
    }

    private PaymentPageHttpScenario Handler => Services.GetRequiredService<PaymentPageHttpScenario>();

    [Fact]
    public void A_missing_booking_is_reported_without_reading_its_finances()
    {
        // Arrange
        var bookingId = Guid.NewGuid();

        // Act
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, bookingId));
        page.WaitForAssertion(() => page.Find("[role='alert']"));

        // Assert
        page.Find("[role='alert']").TextContent.ShouldBe("Booking could not be loaded.");
        Handler.Transport.Requests.Select(request => request.Message.RequestUri?.AbsolutePath).ToArray().ShouldBe(["/api/v1/staff"]);
    }

    [Theory]
    [InlineData("BRL", "EUR", "USD")]
    [InlineData("EUR", "BRL", "USD")]
    [InlineData("USD", "BRL", "EUR")]
    public void Payments_are_kept_in_the_tours_currency_and_quoted_into_the_others(string currency, string quoted, string alsoQuoted)
    {
        // Arrange
        var booking = BuildBookingDto(currency: currency);
        bookings.AddBooking(booking);
        Handler.ReadStatus = HttpStatusCode.NotFound;

        // Act
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.Find("#schedule-obligation"));

        // Assert
        page.Find("label[for='schedule-obligation']").TextContent.ShouldBe($"{currency} obligation");
        page.Find("#receipt-currency").GetAttribute("value").ShouldBe(currency);
        page.FindAll("#quote-currency option").Select(option => option.TextContent).ShouldBe([quoted, alsoQuoted]);
        page.Find("label[for='quote-rate']").TextContent.ShouldBe($"{quoted} per {currency}");
    }

    [Fact]
    public void A_booking_without_financial_history_opens_with_empty_forms()
    {
        // Arrange
        var booking = BuildBookingDto(currency: "EUR");
        bookings.AddBooking(booking);
        Handler.ReadStatus = HttpStatusCode.NotFound;

        // Act
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.Find("#schedule-obligation"));

        // Assert
        page.FindAll("[role='alert']").ShouldBeEmpty();
        page.Markup.ShouldNotContain("Financial history could not be loaded.", StringComparison.Ordinal);
    }

    [Fact]
    public void A_schedule_draft_sends_only_the_installments_that_remain()
    {
        // Arrange
        var booking = BuildBookingDto(currency: "EUR");
        bookings.AddBooking(booking);
        Handler.FinancialHistory = PaymentPageData.History;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.Find("#schedule-obligation"));
        page.Find("#schedule-obligation").Change("400");
        var add = page.FindAll("button").ShouldHaveSingleItem(item => item.TextContent == "Add installment");
        add.Click();
        add.Click();
        page.Find("#installment-amount-0").Change("150");
        page.Find("#installment-amount-1").Change("250");
        page.Find("#installment-date-1").Change("2030-03-04");
        page.FindAll("button").ShouldHaveSingleItem(item => item.TextContent == "Remove installment 1").Click();

        // Act
        page.FindAll("button").ShouldHaveSingleItem(item => item.TextContent == "Save unapproved schedule").Click();

        // Assert
        page.WaitForAssertion(() => Handler.Keys.Count.ShouldBe(1));
        Handler.Paths[0].ShouldEndWith("/schedules", StringComparison.Ordinal);
        using var payload = JsonDocument.Parse(Handler.Payloads[0]);
        var installment = payload.RootElement.GetProperty("installments").EnumerateArray().ToArray().ShouldHaveSingleItem();
        installment.GetProperty("amount").GetDecimal().ShouldBe(250m);
        installment.GetProperty("dueDate").GetString().ShouldBe("2030-03-04");
    }
}
