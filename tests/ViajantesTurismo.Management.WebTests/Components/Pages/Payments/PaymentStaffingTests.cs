using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Payments;

namespace ViajantesTurismo.Management.WebTests.Components.Pages.Payments;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class PaymentStaffingTests : BunitContext
{
    private readonly FakeBookingsApiClient _bookings = new();

    public PaymentStaffingTests()
    {
        Services.AddSingleton<PaymentPageHttpScenario>();
        Services.AddSingleton(provider => new HttpClient(provider.GetRequiredService<PaymentPageHttpScenario>().Transport, disposeHandler: false) { BaseAddress = new Uri("https://payments.example.test") });
        Services.AddSingleton<IBookingsApiClient>(_bookings);
        Services.AddSingleton<IBookingPaymentsApiClient>(provider => new BookingPaymentsApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton<IPaymentAccountsApiClient>(provider => new PaymentAccountsApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton<IStaffDirectoryApiClient>(provider => new StaffDirectoryApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton<IPaymentInstructionsApiClient>(provider => PaymentInstructionsApiClient.WithLatestReviewOnly(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<AuthenticationStateProvider>(new ChangeableAuthenticationStateProvider(new RecordingClaimsPrincipal("owner")));
        Services.AddAuthorizationCore();
        Services.AddSingleton<IAuthorizationService, DefaultAuthorizationService>();
        Services.AddSingleton<IAuthorizationPolicyProvider, DefaultAuthorizationPolicyProvider>();
        Services.AddCascadingAuthenticationState();
    }

    private PaymentPageHttpScenario Handler => Services.GetRequiredService<PaymentPageHttpScenario>();

    [Fact]
    public void A_single_admin_is_not_offered_an_unusable_account_review()
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        Handler.StaffDirectory = PaymentPageData.SoleActiveStaff;

        // Act
        var page = Render<Accounts>();

        // Assert
        page.WaitForAssertion(() => page.FindAll("tbody tr").Count.ShouldBe(3));
        PaymentPageAuthentication.ReviewButtons(page, "Independent review").ShouldBeEmpty();
        page.FindAll("button").Select(button => button.TextContent).ShouldContain("Verify");
    }

    [Fact]
    public void A_single_admin_is_not_offered_an_unusable_financial_or_instruction_review()
    {
        // Arrange
        var booking = BuildBookingDto() with
        {
            Currency = "EUR"
        };
        _bookings.AddBooking(booking);
        PaymentPageAuthentication.ServeReviewableInstruction(Handler);
        Handler.StaffDirectory = PaymentPageData.SoleActiveStaff;

        // Act
        var finances = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        var instructions = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, booking.Id));

        // Assert
        finances.WaitForAssertion(() => finances.Find("#schedule-obligation"));
        instructions.WaitForAssertion(() => instructions.Find("#instruction-account"));
        PaymentPageAuthentication.ReviewButtons(finances, "Independent review").ShouldBeEmpty();
        PaymentPageAuthentication.ReviewButtons(instructions, "Independent review").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public void An_unreadable_staff_directory_hides_account_review_behind_a_non_blocking_notice(HttpStatusCode status)
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        Handler.StaffDirectoryStatus = status;

        // Act
        var page = Render<Accounts>();

        // Assert
        page.WaitForAssertion(() => page.FindAll("tbody tr").Count.ShouldBe(3));
        PaymentPageAuthentication.ReviewButtons(page, "Independent review").ShouldBeEmpty();
        page.Find("[data-staff-directory-unavailable]").GetAttribute("role").ShouldBe("status");
        page.FindAll("button").Select(button => button.TextContent).ShouldContain("Verify");
    }

    [Fact]
    public void An_unreadable_staff_directory_hides_financial_and_instruction_review_behind_a_non_blocking_notice()
    {
        // Arrange
        var booking = BuildBookingDto() with
        {
            Currency = "EUR"
        };
        _bookings.AddBooking(booking);
        PaymentPageAuthentication.ServeReviewableInstruction(Handler);
        Handler.StaffDirectoryStatus = HttpStatusCode.Forbidden;

        // Act
        var finances = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        var instructions = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, booking.Id));

        // Assert
        finances.WaitForAssertion(() => finances.Find("#schedule-obligation"));
        instructions.WaitForAssertion(() => instructions.Find("#instruction-account"));
        PaymentPageAuthentication.ReviewButtons(finances, "Independent review").ShouldBeEmpty();
        PaymentPageAuthentication.ReviewButtons(instructions, "Independent review").ShouldBeEmpty();
        finances.Find("[data-staff-directory-unavailable]").GetAttribute("role").ShouldBe("status");
        instructions.Find("[data-staff-directory-unavailable]").GetAttribute("role").ShouldBe("status");
    }

    [Fact]
    public void A_readable_staff_directory_shows_no_unavailable_notice()
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        Handler.StaffDirectory = PaymentPageData.TwoActiveStaff;

        // Act
        var page = Render<Accounts>();

        // Assert
        page.WaitForAssertion(() => page.FindAll("tbody tr").Count.ShouldBe(3));
        page.FindAll("[data-staff-directory-unavailable]").ShouldBeEmpty();
    }

    [Fact]
    public void With_two_active_members_independent_review_is_offered_to_another_admin()
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        Handler.StaffDirectory = PaymentPageData.TwoActiveStaff;

        // Act
        var page = Render<Accounts>();

        // Assert
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Independent review").Count.ShouldBeGreaterThan(0));
    }

    [Fact]
    public void Self_approved_financial_records_show_the_active_staff_count_each_decision_used()
    {
        // Arrange
        var booking = BuildBookingDto() with
        {
            Currency = "EUR"
        };
        _bookings.AddBooking(booking);
        var history = JsonNode.Parse(PaymentPageData.History).ShouldNotBeNull();
        history["schedules"]![0]!["approval"]!["activeStaffCount"] = 1;
        history["quotes"]![0]!["approval"]!["activeStaffCount"] = 3;
        var reconciliation = history["reconciliations"]![0]!["approval"]!;
        reconciliation["approvedBy"] = "other-admin";
        reconciliation["approvedAt"] = "2030-01-05T12:00:00Z";
        reconciliation["selfApproved"] = true;
        reconciliation["activeStaffCount"] = 1;
        history["refunds"]![1]!["approval"]!["activeStaffCount"] = 2;
        Handler.FinancialHistory = history.ToJsonString();
        Handler.StaffDirectory = PaymentPageData.SoleActiveStaff;

        // Act
        var finances = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));

        // Assert
        finances.WaitForAssertion(() => finances.Find("#schedule-obligation"));
        finances.FindAll("[data-staff-count]").Select(count => count.TextContent).ShouldBe(
        [
            "with 1 active staff member",
            "with 3 active staff members",
            string.Empty,
            "with 1 active staff member",
            "with 2 active staff members",
        ]);
    }

    [Fact]
    public void With_two_active_members_an_admin_is_not_offered_a_review_of_records_they_created()
    {
        // Arrange
        var booking = BuildBookingDto() with
        {
            Currency = "EUR"
        };
        _bookings.AddBooking(booking);
        Handler.FinancialHistory = PaymentPageData.History.Replace("\"createdBy\": \"other-admin\"", "\"createdBy\": \"owner\"", StringComparison.Ordinal);
        Handler.StaffDirectory = PaymentPageData.TwoActiveStaff;

        // Act
        var finances = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));

        // Assert
        finances.WaitForAssertion(() => finances.Find("#schedule-obligation"));
        finances.FindAll("[data-staff-directory-unavailable]").ShouldBeEmpty();
        PaymentPageAuthentication.ReviewButtons(finances, "Independent review").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_staff_directory_the_session_or_transport_cannot_reach_leaves_review_unavailable()
    {
        // Arrange
        var expired = new UnreachableStaffDirectoryApiClient(new UserTokenUnavailableException());
        var unreachable = new UnreachableStaffDirectoryApiClient(new HttpRequestException("synthetic transport failure"));

        // Act
        var afterExpiry = await PaymentStaffing.Read(expired);
        var afterTransportFailure = await PaymentStaffing.Read(unreachable);

        // Assert
        afterExpiry.ShouldBe(PaymentStaffingState.Unavailable);
        afterTransportFailure.ShouldBe(PaymentStaffingState.Unavailable);
    }
}
