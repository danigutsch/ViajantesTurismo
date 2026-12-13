using System.Net;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Payments;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>Protects staff from sending saved money movements a second time.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class FinancesFormResetTests : BunitContext
{
    private const string RecordReceipt = "Record pending receipt";
    private readonly Guid _bookingId;

    public FinancesFormResetTests()
    {
        var booking = BuildBookingDto(currency: "EUR");
        var bookings = new FakeBookingsApiClient();
        bookings.AddBooking(booking);
        _bookingId = booking.Id;
        Services.AddSingleton<PaymentPageHttpScenario>();
        Services.AddSingleton(provider => new HttpClient(provider.GetRequiredService<PaymentPageHttpScenario>().Transport, disposeHandler: false) { BaseAddress = new Uri("https://payments.example.test") });
        Services.AddSingleton<IBookingsApiClient>(bookings);
        Services.AddSingleton<IBookingPaymentsApiClient>(provider => new BookingPaymentsApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton<IStaffDirectoryApiClient>(provider => new StaffDirectoryApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton(TimeProvider.System);
        var authorization = AddAuthorization();
        authorization.SetAuthorized("owner");
        authorization.SetRoles("Admin");
        Handler.FinancialHistory = PaymentPageData.History;
    }

    private PaymentPageHttpScenario Handler => Services.GetRequiredService<PaymentPageHttpScenario>();

    [Theory]
    [InlineData(RecordReceipt, "#receipt-gross", "100", "The receipt was recorded. It is pending reconciliation.")]
    [InlineData(RecordReceipt, "#receipt-reference", "bank-evidence", "The receipt was recorded. It is pending reconciliation.")]
    [InlineData("Save unapproved schedule", "#schedule-obligation", "100", "The schedule draft was saved. It is not approved yet.")]
    [InlineData("Save unapproved quote", "#quote-reference", "agreement", "The quote draft was saved. It is not approved yet.")]
    [InlineData("Save unapproved reconciliation", "#reconcile-eur", "100", "The reconciliation draft was saved. It is not approved yet.")]
    [InlineData("Save unapproved refund record", "#refund-actual", "100", "The refund record was saved. It is not approved yet.")]
    public void A_saved_form_is_emptied_and_its_outcome_announced(string button, string field, string entered, string announcement)
    {
        // Arrange
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, _bookingId));
        page.WaitForAssertion(() => page.Find(field));
        var empty = page.Find(field).GetAttribute("value") ?? string.Empty;
        page.FindAll("label").ShouldHaveSingleItem(item => item.TextContent.Contains("I checked evidence", StringComparison.Ordinal)).QuerySelector("input").ShouldNotBeNull().Change(true);
        page.Find(field).Change(entered);

        // Act
        PaymentPageAuthentication.ReviewButtons(page, button).ShouldHaveSingleItem().Click();

        // Assert
        page.WaitForAssertion(() => page.Find(".alert-success[role=status]").TextContent.ShouldBe(announcement));
        var afterSaving = page.Find(field).GetAttribute("value") ?? string.Empty;
        afterSaving.ShouldBe(empty);
        Handler.Keys.Count.ShouldBe(1);
    }

    [Fact]
    public void A_receipt_saved_by_a_retry_is_emptied_too()
    {
        // Arrange
        Handler.FailNextSubmission = true;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, _bookingId));
        page.WaitForAssertion(() => page.Find("#receipt-reference"));
        page.Find("#receipt-reference").Change("bank-evidence");
        PaymentPageAuthentication.ReviewButtons(page, RecordReceipt).ShouldHaveSingleItem().Click();
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Retry same submission").Count.ShouldBe(1));
        var entryWhileUnknown = page.Find("#receipt-reference").GetAttribute("value");

        // Act
        PaymentPageAuthentication.ReviewButtons(page, "Retry same submission").ShouldHaveSingleItem().Click();

        // Assert
        page.WaitForAssertion(() => page.FindAll(".alert-success[role=status]").Count.ShouldBe(1));
        entryWhileUnknown.ShouldBe("bank-evidence");
        var afterRetry = page.Find("#receipt-reference").GetAttribute("value") ?? string.Empty;
        afterRetry.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Conflict)]
    public void A_refused_receipt_keeps_what_was_entered_and_announces_no_success(HttpStatusCode status)
    {
        // Arrange
        Handler.SubmissionStatus = status;
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, _bookingId));
        page.WaitForAssertion(() => page.Find("#receipt-reference"));
        page.Find("#receipt-reference").Change("bank-evidence");

        // Act
        PaymentPageAuthentication.ReviewButtons(page, RecordReceipt).ShouldHaveSingleItem().Click();

        // Assert
        page.WaitForAssertion(() => page.FindAll(".alert-danger[role=alert]").Count.ShouldBe(1));
        page.Find("#receipt-reference").GetAttribute("value").ShouldBe("bank-evidence");
        page.FindAll(".alert-success").Count.ShouldBe(0);
    }

    [Theory]
    [InlineData("Review allocation", "allocate", "Explicit EUR installment selections")]
    [InlineData("Review release", "release", "Historical allocations to release before reassigning")]
    public void Confirmed_allocations_are_removed_from_the_form(string review, string operation, string legend)
    {
        // Arrange
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, _bookingId));
        page.WaitForAssertion(() => page.Find("#allocation-receipt"));
        var editor = page.FindAll("fieldset").Last(item => item.Children[0].TextContent == legend && item.ParentElement?.QuerySelector("#allocation-receipt") is not null);
        editor.QuerySelectorAll("button")[^1].Click();
        page.FindAll($"#{operation}-amount-0").Count.ShouldBe(1);
        PaymentPageAuthentication.ReviewButtons(page, review).ShouldHaveSingleItem().Click();
        page.Find("section[aria-labelledby='financial-confirm'] input[type=checkbox]").Change(true);

        // Act
        PaymentPageAuthentication.ReviewButtons(page, $"Confirm {operation}").ShouldHaveSingleItem().Click();

        // Assert
        page.WaitForAssertion(() => page.Find(".alert-success[role=status]").TextContent.ShouldBe($"The {operation} action was completed."));
        page.FindAll($"#{operation}-amount-0").Count.ShouldBe(0);
    }
}
