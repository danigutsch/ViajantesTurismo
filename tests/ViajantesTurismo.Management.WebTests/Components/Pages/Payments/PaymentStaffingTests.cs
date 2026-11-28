using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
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
}
