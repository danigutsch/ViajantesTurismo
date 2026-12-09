using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Payments;

namespace ViajantesTurismo.Management.WebTests.Components.Pages.Payments;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class InstructionsPageGuardTests : BunitContext
{
    private const string Generate = "Save generated unapproved draft";
    private const string Confirmation = "section[aria-labelledby='instruction-confirm'] input[type=checkbox]";

    public InstructionsPageGuardTests()
    {
        Services.AddSingleton<PaymentPageHttpScenario>();
        Services.AddSingleton(provider => new PaymentProjectionResponseGate(provider.GetRequiredService<PaymentPageHttpScenario>().Transport));
        Services.AddSingleton(provider => new HttpClient(provider.GetRequiredService<PaymentProjectionResponseGate>(), disposeHandler: false) { BaseAddress = new Uri("https://payments.example.test") });
        Services.AddSingleton<IBookingPaymentsApiClient>(provider => new BookingPaymentsApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton<IPaymentAccountsApiClient>(provider => new PaymentAccountsApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton<IStaffDirectoryApiClient>(provider => new StaffDirectoryApiClient(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton<IPaymentInstructionsApiClient>(provider => PaymentInstructionsApiClient.WithLatestReviewOnly(provider.GetRequiredService<HttpClient>()));
        Services.AddSingleton(TimeProvider.System);
        var authorization = AddAuthorization();
        authorization.SetAuthorized("owner");
        authorization.SetRoles("Admin");
    }

    private PaymentPageHttpScenario Handler => Services.GetRequiredService<PaymentPageHttpScenario>();
    private PaymentProjectionResponseGate ProjectionGate => Services.GetRequiredService<PaymentProjectionResponseGate>();

    [Fact]
    public async Task Revisions_answered_after_switching_booking_do_not_replace_the_new_bookings_revisions()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var bookingId = Guid.CreateVersion7();
        var otherBookingId = Guid.CreateVersion7();
        Handler.Accounts = PaymentPageData.Accounts;
        Handler.FinancialHistory = PaymentPageData.History;
        Handler.Instructions = PaymentPageData.InstructionRevisions(bookingId, 3);
        var page = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, bookingId));
        page.WaitForAssertion(() => page.FindAll("section.card h2").Count.ShouldBe(3));
        var refresh = PaymentPageAuthentication.ReviewButtons(page, "Refresh").ShouldHaveSingleItem();
        ProjectionGate.HoldNext("/payment-instructions/page", string.Empty);

        // Act
        await ProjectionGate.CompleteAfter(() => refresh.ClickAsync(new MouseEventArgs()), () =>
        {
            Handler.Instructions = PaymentPageData.InstructionRevisions(otherBookingId, 1);
            page.Render(parameters => parameters.Add(value => value.BookingId, otherBookingId));
            page.WaitForAssertion(() => page.FindAll("section.card h2").Count.ShouldBe(1));
        }, ct);

        // Assert
        page.WaitForAssertion(() => page.FindAll("[role=status]").ShouldBeEmpty());
        page.FindAll("section.card h2").Count.ShouldBe(1);
        page.FindAll("[role=alert]").ShouldBeEmpty();
    }

    [Fact]
    public void An_installment_ticked_and_then_cleared_is_left_out_of_the_generated_draft()
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        Handler.FinancialHistory = PaymentPageData.History;
        var page = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, Guid.CreateVersion7()));
        page.WaitForAssertion(() => page.Find("#instruction-account"));
        page.Find("#instruction-account").Change("00000001-1111-1111-1111-111111111111");
        page.Find("fieldset fieldset input[type=checkbox]").Change(true);
        page.Find("fieldset fieldset [role=status]").TextContent.ShouldBe("Installments selected: 1");

        // Act
        page.Find("fieldset fieldset input[type=checkbox]").Change(false);
        PaymentPageAuthentication.ReviewButtons(page, Generate).ShouldHaveSingleItem().Click();

        // Assert
        page.WaitForAssertion(() => Handler.Keys.Count.ShouldBe(1));
        page.FindAll("fieldset fieldset [role=status]").ShouldBeEmpty();
        using var payload = JsonDocument.Parse(Handler.Payloads[0]);
        payload.RootElement.GetProperty("installmentIds").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public void A_confirmation_that_was_unticked_before_the_click_arrives_submits_nothing()
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        Handler.FinancialHistory = PaymentPageData.History;
        Handler.Instructions = "[" + PaymentPageData.Instruction + "]";
        var page = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, Guid.CreateVersion7()));
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Approve summary").ShouldNotBeEmpty());
        PaymentPageAuthentication.ReviewButtons(page, "Approve summary").ShouldHaveSingleItem().Click();
        page.Find(Confirmation).Change(true);
        var confirm = PaymentPageAuthentication.ReviewButtons(page, "Confirm approve").ShouldHaveSingleItem();
        page.Find(Confirmation).Change(false);

        // Act
        confirm.Click();

        // Assert
        Handler.Keys.ShouldBeEmpty();
        page.FindAll("#instruction-confirm").Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_confirmation_clicked_while_the_page_reloads_submits_nothing()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        Handler.Accounts = PaymentPageData.Accounts;
        Handler.FinancialHistory = PaymentPageData.History;
        Handler.Instructions = "[" + PaymentPageData.Instruction + "]";
        var page = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, Guid.CreateVersion7()));
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Approve summary").ShouldNotBeEmpty());
        await PaymentPageAuthentication.ReviewButtons(page, "Approve summary").ShouldHaveSingleItem().ClickAsync(new MouseEventArgs());
        await page.Find(Confirmation).ChangeAsync(new ChangeEventArgs { Value = true });
        var confirm = PaymentPageAuthentication.ReviewButtons(page, "Confirm approve").ShouldHaveSingleItem();
        var refresh = PaymentPageAuthentication.ReviewButtons(page, "Refresh").ShouldHaveSingleItem();
        ProjectionGate.HoldNext("/payment-instructions/page", string.Empty);

        // Act
        await ProjectionGate.CompleteAfter(() => refresh.ClickAsync(new MouseEventArgs()), () =>
        {
            page.WaitForAssertion(() => page.Find("[role=status]").TextContent.ShouldContain("Loading instruction revisions", StringComparison.Ordinal));
            confirm.Click();
        }, ct);

        // Assert
        page.WaitForAssertion(() => page.FindAll("[role=status]").ShouldBeEmpty());
        Handler.Keys.ShouldBeEmpty();
        page.FindAll("#instruction-confirm").Count.ShouldBe(1);
    }

    [Fact]
    public void A_second_generation_while_the_first_outcome_is_unknown_sends_nothing_more()
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        Handler.FinancialHistory = PaymentPageData.History;
        Handler.FailNextSubmission = true;
        var page = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, Guid.CreateVersion7()));
        page.WaitForAssertion(() => page.Find("#instruction-account"));
        page.Find("#instruction-account").Change("00000001-1111-1111-1111-111111111111");
        var generate = PaymentPageAuthentication.ReviewButtons(page, Generate).ShouldHaveSingleItem();
        generate.Click();
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Retry same submission").Count.ShouldBe(1));

        // Act
        generate.Click();

        // Assert
        Handler.Keys.Count.ShouldBe(1);
        PaymentPageAuthentication.ReviewButtons(page, "Retry same submission").Count.ShouldBe(1);
    }

    [Fact]
    public void Returning_to_no_quote_clears_the_quote_and_a_retained_quote_can_be_chosen_again_from_another_page()
    {
        // Arrange
        const string quoteId = "00000029-4444-4444-4444-444444444444";
        var bookingId = Guid.CreateVersion7();
        Handler.Accounts = PaymentPageData.VerifiedAccounts(1);
        Handler.FinancialHistory = PaymentPageData.InstructionChoiceHistory(bookingId, eligibleCount: 51);
        var page = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, bookingId));
        page.WaitForAssertion(() => page.Find("#instruction-quote"));
        page.Find("#instruction-account").Change("00000001-1111-1111-1111-111111111111");
        page.Find("#instruction-quote").Change(quoteId);
        page.Find("nav[aria-label='Approved quote pages'] button:last-child").Click();
        page.WaitForAssertion(() => page.Find("#instruction-quote option[value='00000042-4444-4444-4444-444444444444']"));
        page.Find("#instruction-quote").Change(quoteId);
        var retained = page.FindAll($"#instruction-quote option[value='{quoteId}']").Count;

        // Act
        page.Find("#instruction-quote").Change(string.Empty);
        var afterClearing = page.FindAll($"#instruction-quote option[value='{quoteId}']").Count;
        PaymentPageAuthentication.ReviewButtons(page, Generate).ShouldHaveSingleItem().Click();

        // Assert
        retained.ShouldBe(1);
        afterClearing.ShouldBe(0);
        page.WaitForAssertion(() => Handler.Keys.Count.ShouldBe(1));
        using var payload = JsonDocument.Parse(Handler.Payloads[0]);
        payload.RootElement.TryGetProperty("quoteId", out var quote).ShouldBeTrue();
        quote.ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData(DocumentStatusDto.Voided)]
    [InlineData(DocumentStatusDto.Superseded)]
    public void A_revision_that_is_no_longer_current_cannot_be_voided_again(DocumentStatusDto status)
    {
        // Arrange
        Handler.Accounts = PaymentPageData.Accounts;
        Handler.FinancialHistory = PaymentPageData.History;
        var instruction = JsonNode.Parse(PaymentPageData.Instruction).ShouldNotBeNull();
        instruction["document"].ShouldNotBeNull()["status"] = (int)status;
        Handler.Instructions = "[" + instruction.ToJsonString() + "]";

        // Act
        var page = Render<Instructions>(parameters => parameters.Add(value => value.BookingId, Guid.CreateVersion7()));
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Select for regeneration").ShouldNotBeEmpty());

        // Assert
        PaymentPageAuthentication.ReviewButtons(page, "Void revision").ShouldBeEmpty();
        PaymentPageAuthentication.ReviewButtons(page, "Approve summary").ShouldBeEmpty();
        page.Find("section.card h2").TextContent.ShouldContain(status.ToString(), StringComparison.Ordinal);
    }
}
