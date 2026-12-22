using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Payments;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class PaymentPageAuthenticationTests : BunitContext
{
    private PaymentPageHttpScenario Handler => Services.GetRequiredService<PaymentPageHttpScenario>();
    private readonly FakeBookingsApiClient _bookings = new();
    private readonly ChangeableAuthenticationStateProvider _authentication = new(new RecordingClaimsPrincipal("owner"));

    public PaymentPageAuthenticationTests()
    {
        this.AddPaymentPageClients();
        Services.AddSingleton<IBookingsApiClient>(_bookings);
        Services.AddSingleton<AuthenticationStateProvider>(_authentication);
        Services.AddAuthorizationCore();
        Services.AddSingleton<IAuthorizationService, DefaultAuthorizationService>();
        Services.AddSingleton<IAuthorizationPolicyProvider, DefaultAuthorizationPolicyProvider>();
        Services.AddCascadingAuthenticationState();
    }

    [Fact]
    public void Accounts_follows_an_authentication_change_for_the_independent_review_check()
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        _authentication.Change(new RecordingClaimsPrincipal("other-admin"));
        var page = Render<Accounts>();
        page.WaitForAssertion(() => page.FindAll("tbody tr").Count.ShouldBe(3));
        PaymentPageAuthentication.ReviewButtons(page, "Independent review").Count.ShouldBe(0);

        // Act
        _authentication.Change(new RecordingClaimsPrincipal("owner"));

        // Assert
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Independent review").Count.ShouldBeGreaterThan(0));
    }

    [Fact]
    public void Finances_follows_an_authentication_change_for_the_independent_review_check()
    {
        // Arrange
        var booking = _bookings.AddEuroBooking();
        Handler.FinancialHistory = PaymentPageData.History;
        _authentication.Change(new RecordingClaimsPrincipal("other-admin"));
        var page = this.OpenFinances(booking.Id, "#schedule-obligation");
        PaymentPageAuthentication.ReviewButtons(page, "Independent review").Count.ShouldBe(0);

        // Act
        _authentication.Change(new RecordingClaimsPrincipal("owner"));

        // Assert
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Independent review").Count.ShouldBeGreaterThan(0));
    }

    [Fact]
    public void Instructions_follows_an_authentication_change_for_the_independent_review_check()
    {
        // Arrange
        PaymentPageAuthentication.ServeReviewableInstruction(Handler);
        _authentication.Change(new RecordingClaimsPrincipal("other-admin"));
        var page = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, Guid.CreateVersion7()));
        page.WaitForAssertion(() => page.Find("#instruction-account"));
        PaymentPageAuthentication.ReviewButtons(page, "Independent review").Count.ShouldBe(0);

        // Act
        _authentication.Change(new RecordingClaimsPrincipal("owner"));

        // Assert
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Independent review").Count.ShouldBeGreaterThan(0));
    }

    [Fact]
    public async Task Accounts_ignores_authentication_changes_after_disposal()
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        var page = Render<Accounts>();
        page.WaitForAssertion(() => page.FindAll("tbody tr").Count.ShouldBe(3));

        var rendered = new RecordingClaimsPrincipal("renderer");
        _authentication.Change(rendered);
        rendered.ClaimLookups.ShouldBeGreaterThan(0);
        await DisposeComponentsAsync();
        var disposed = new RecordingClaimsPrincipal("disposed");

        // Act
        _authentication.Change(disposed);

        // Assert
        disposed.ClaimLookups.ShouldBe(0);
    }

    [Fact]
    public async Task Finances_ignores_authentication_changes_after_disposal()
    {
        // Arrange
        var booking = _bookings.AddEuroBooking();
        var page = Render<Finances>(parameters => parameters.Add(value => value.BookingId, booking.Id));
        page.WaitForAssertion(() => page.Find("#receipt-gross"));

        var rendered = new RecordingClaimsPrincipal("renderer");
        _authentication.Change(rendered);
        rendered.ClaimLookups.ShouldBeGreaterThan(0);
        await DisposeComponentsAsync();
        var disposed = new RecordingClaimsPrincipal("disposed");

        // Act
        _authentication.Change(disposed);

        // Assert
        disposed.ClaimLookups.ShouldBe(0);
    }

    [Fact]
    public async Task Instructions_ignores_authentication_changes_after_disposal()
    {
        // Arrange
        PaymentPageAuthentication.ServeReviewableInstruction(Handler);
        var page = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, Guid.CreateVersion7()));
        page.WaitForAssertion(() => page.Find("#instruction-account"));

        var rendered = new RecordingClaimsPrincipal("renderer");
        _authentication.Change(rendered);
        rendered.ClaimLookups.ShouldBeGreaterThan(0);
        await DisposeComponentsAsync();
        var disposed = new RecordingClaimsPrincipal("disposed");

        // Act
        _authentication.Change(disposed);

        // Assert
        disposed.ClaimLookups.ShouldBe(0);
    }
}
