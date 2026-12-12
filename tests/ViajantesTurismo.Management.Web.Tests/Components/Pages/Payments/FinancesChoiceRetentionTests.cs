using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Payments;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class FinancesChoiceRetentionTests : BunitContext
{
    private readonly Guid _bookingId;

    public FinancesChoiceRetentionTests()
    {
        var booking = BuildBookingDto(currency: "EUR");
        var bookings = new FakeBookingsApiClient();
        bookings.AddBooking(booking);
        _bookingId = booking.Id;
        Services.AddSingleton<IBookingsApiClient>(bookings);
        Services.AddSingleton<BookingFinancialPagingScenario>();
        Services.AddSingleton(services => new HttpClient(services.GetRequiredService<BookingFinancialPagingScenario>().Transport, disposeHandler: false) { BaseAddress = new Uri("https://payments.example.test") });
        Services.AddSingleton<IBookingPaymentsApiClient>(services => new BookingPaymentsApiClient(services.GetRequiredService<HttpClient>()));
        Services.AddSingleton<StaffDirectoryStub>();
        Services.AddSingleton(services => services.GetRequiredService<StaffDirectoryStub>().Client);
        Services.AddSingleton(TimeProvider.System);
        var authorization = AddAuthorization();
        authorization.SetAuthorized("owner");
        authorization.SetRoles("Admin");
    }

    [Theory]
    [InlineData("#reconcile-receipt", "Reconciliation receipt choice pages")]
    [InlineData("#refund-receipt", "Refund receipt choice pages")]
    [InlineData("#reconcile-quote", "Settlement quote choice pages")]
    [InlineData("#refund-quote", "Refund quote choice pages")]
    public void A_choice_made_on_one_page_stays_selected_after_browsing_to_another_page(string select, string pagerLabel)
    {
        // Arrange
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, _bookingId));
        var pager = $"nav[aria-label='{pagerLabel}']";
        page.WaitForAssertion(() => page.Find(pager));
        var chosen = page.Find($"{select} option:nth-child(2)").GetAttribute("value").ShouldNotBeNull();
        page.Find(select).Change(chosen);

        // Act
        page.Find($"{pager} button:last-child").Click();
        page.WaitForAssertion(() => page.Find(pager).TextContent.ShouldContain("Page 2 of 2", StringComparison.Ordinal));

        // Assert
        page.Find($"{select} option[value='{chosen}']").TextContent.ShouldBe($"Selected {chosen}");
        page.FindAll($"{select} option").Count.ShouldBe(3);
    }
}
