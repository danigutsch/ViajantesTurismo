using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Web;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Payments;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class AccountsPageGuardTests : BunitContext
{
    private const string Confirmation = "section[aria-labelledby='account-confirm-title'] input[type=checkbox]";

    public AccountsPageGuardTests()
    {
        Services.AddSingleton<PaymentPageHttpScenario>();
        Services.AddSingleton(provider => new PaymentProjectionResponseGate(provider.GetRequiredService<PaymentPageHttpScenario>().Transport));
        Services.AddSingleton(provider => new HttpClient(provider.GetRequiredService<PaymentProjectionResponseGate>(), disposeHandler: false) { BaseAddress = new Uri("https://payments.example.test") });
        Services.AddSingleton<IPaymentAccountsApiClient>(provider => new PaymentAccountsApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton<IStaffDirectoryApiClient>(provider => new StaffDirectoryApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton(TimeProvider.System);
        var authorization = AddAuthorization();
        authorization.SetAuthorized("owner");
        authorization.SetRoles("Admin");
    }

    private PaymentPageHttpScenario Handler => Services.GetRequiredService<PaymentPageHttpScenario>();
    private PaymentProjectionResponseGate ProjectionGate => Services.GetRequiredService<PaymentProjectionResponseGate>();

    [Fact]
    public async Task Paging_is_unavailable_and_a_loading_status_is_announced_while_the_next_page_loads()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        Handler.Accounts = PaymentPageData.VerifiedAccounts(60);
        var page = Render<Accounts>();
        page.WaitForAssertion(() => page.Find("nav[aria-label='Payment account pages']").TextContent.ShouldContain("Page 1 of 3", StringComparison.Ordinal));
        var next = page.Find("button[aria-label='Next payment accounts page']");
        var loading = string.Empty;
        var pagersDisabled = false;
        ProjectionGate.HoldNext("/payment-accounts/page", "page=2");

        // Act
        await ProjectionGate.CompleteAfter(() => next.ClickAsync(new MouseEventArgs()), () =>
        {
            page.WaitForAssertion(() => page.Find("[role=status]"));
            loading = page.Find("[role=status]").TextContent;
            pagersDisabled = page.FindAll("nav[aria-label='Payment account pages'] button").All(button => button.HasAttribute("disabled"));
        }, ct);

        // Assert
        loading.ShouldBe("Loading payment accounts…");
        pagersDisabled.ShouldBeTrue();
        page.WaitForAssertion(() => page.Find("nav[aria-label='Payment account pages']").TextContent.ShouldContain("Page 2 of 3", StringComparison.Ordinal));
        page.FindAll("nav[aria-label='Payment account pages'] button").Count(button => button.HasAttribute("disabled")).ShouldBe(0);
        page.FindAll("[role=status]").ShouldBeEmpty();
    }

    [Fact]
    public void A_confirmation_that_was_unticked_before_the_click_arrives_submits_nothing()
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        var page = Render<Accounts>();
        page.WaitForAssertion(() => page.FindAll("tbody tr").Count.ShouldBe(3));
        PaymentPageAuthentication.ReviewButtons(page, "Retire")[0].Click();
        page.Find(Confirmation).Change(true);
        var confirm = PaymentPageAuthentication.ReviewButtons(page, "Confirm retire").ShouldHaveSingleItem();
        page.Find(Confirmation).Change(false);

        // Act
        confirm.Click();

        // Assert
        Handler.Keys.ShouldBeEmpty();
        page.FindAll("#account-confirm-title").Count.ShouldBe(1);
    }

    [Fact]
    public void A_second_draft_submission_while_the_first_outcome_is_unknown_sends_nothing_more()
    {
        // Arrange
        Handler.FailNextSubmission = true;
        var page = Render<Accounts>();
        page.WaitForAssertion(() => page.Find("#account-label"));
        page.Find("#account-label").Change("Synthetic recipient");
        page.Find("#recipient-name").Change("Synthetic Holder");
        page.Find("#account-iban").Change("DE00000000000000000000");
        page.Find("#account-bic").Change("TESTDEFFXXX");
        page.Find("form").Submit();
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Retry same submission").Count.ShouldBe(1));

        // Act
        page.Find("form").Submit();

        // Assert
        Handler.Keys.Count.ShouldBe(1);
        PaymentPageAuthentication.ReviewButtons(page, "Retry same submission").Count.ShouldBe(1);
        page.Find("[role=alert].alert-warning").TextContent.ShouldContain("saving the recipient draft", StringComparison.Ordinal);
    }

    [Fact]
    public void An_edit_that_lost_a_race_keeps_the_typed_details_and_is_saved_against_the_current_version()
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        var page = Render<Accounts>();
        page.WaitForAssertion(() => page.FindAll("tbody tr").Count.ShouldBe(3));
        PaymentPageAuthentication.ReviewButtons(page, "Edit recipient")[0].Click();
        page.WaitForAssertion(() => page.Markup.ShouldContain("New unverified recipient revision", StringComparison.Ordinal));
        page.Find("#account-label").Change("Typed label");
        Handler.Accounts = PaymentPageData.Accounts.Replace("\"version\": 7", "\"version\": 8", StringComparison.Ordinal);
        Handler.SubmissionStatus = HttpStatusCode.Conflict;

        // Act
        page.Find("form").Submit();
        page.WaitForAssertion(() => page.Markup.ShouldContain("The account changed", StringComparison.Ordinal));
        var typed = page.Find("#account-label").GetAttribute("value");
        Handler.SubmissionStatus = HttpStatusCode.OK;
        page.Find("form").Submit();
        page.WaitForAssertion(() => Handler.Keys.Count.ShouldBe(2));

        // Assert
        typed.ShouldBe("Typed label");
        using var saved = JsonDocument.Parse(Handler.Payloads[1]);
        saved.RootElement.GetProperty("label").GetString().ShouldBe("Typed label");
        saved.RootElement.GetProperty("expectedVersion").GetInt64().ShouldBe(8);
        Handler.Keys[1].ShouldNotBe(Handler.Keys[0]);
    }
}
