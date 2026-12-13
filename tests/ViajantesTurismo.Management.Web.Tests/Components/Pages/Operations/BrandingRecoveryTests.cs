using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;
using ContractConstants = ViajantesTurismo.Admin.Contracts.Application.ContractConstants;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class BrandingRecoveryTests : BunitContext
{
    private const string ReasonSelector = "#branding-recovery-begin-reason";
    private const string ReseedEvent = "0199f0aa-0000-7000-8000-00000000000e";
    private const string ReseedEpoch = "0199f0aa-0000-7000-8000-0000000000e2";

    [Fact]
    public void Branding_recovery_requires_only_the_admin_role()
    {
        // Arrange
        var type = typeof(BrandingRecovery);

        // Act
        var policy = type.GetCustomAttributes(typeof(AuthorizeAttribute), false).OfType<AuthorizeAttribute>().ShouldHaveSingleItem();

        // Assert
        policy.Roles.ShouldBe("Admin");
    }

    [Fact]
    public async Task A_ready_projection_offers_begin_and_the_admin_confirms_it_with_a_private_reason()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Ready, BrandingRecoveryScenario.Recovering);
        var page = Render<BrandingRecovery>();

        // Act
        var status = page.Find("section[aria-label='Projection status']").TextContent;
        var offersReseed = page.FindAll("section[aria-label='Authorize reseed']").Count;
        await page.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = "  Projection lost after restore  " });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm begin recovery").ClickAsync();

        // Assert
        status.ShouldContain("Ready", StringComparison.Ordinal);
        status.ShouldContain(BrandingRecoveryScenario.Epoch, StringComparison.Ordinal);
        offersReseed.ShouldBe(0);
        var request = scenario.Actions.ShouldHaveSingleItem();
        request.Message.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe("/api/v1/operations/branding-recovery/begin");
        using var body = JsonDocument.Parse(request.Body.ShouldNotBeNull());
        body.RootElement.GetProperty("requestId").GetGuid().ShouldNotBe(Guid.Empty);
        body.RootElement.GetProperty("confirmed").GetBoolean().ShouldBeTrue();
        body.RootElement.GetProperty("reason").GetString().ShouldBe("Projection lost after restore");
        scenario.Reads.Count.ShouldBe(2);
        page.Find("[role='status']").TextContent.ShouldContain("Recovery began", StringComparison.Ordinal);
        page.Find("section[aria-label='Projection status']").TextContent.ShouldContain("Recovering since 2026-11-28 09:00:00Z", StringComparison.Ordinal);
        page.FindAll("section[aria-label='Authorize reseed']").ShouldHaveSingleItem();
        page.Markup.ShouldNotContain("Projection lost after restore", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_recovering_projection_authorizes_the_exact_reseed_against_the_watermark_it_read()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Recovering);
        var page = Render<BrandingRecovery>();

        // Act
        var offersBegin = page.FindAll("section[aria-label='Begin recovery']").Count;
        await page.Find("#branding-reseed-event").InputAsync(new ChangeEventArgs { Value = ReseedEvent });
        await page.Find("#branding-reseed-epoch").InputAsync(new ChangeEventArgs { Value = ReseedEpoch });
        await page.Find("#branding-reseed-revision").InputAsync(new ChangeEventArgs { Value = "1" });
        await page.Find("#branding-reseed-incident").InputAsync(new ChangeEventArgs { Value = "INC-42" });
        await page.Find("#branding-reseed-reason").InputAsync(new ChangeEventArgs { Value = "Republish the restored settings" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm reseed authorization").ClickAsync();

        // Assert
        offersBegin.ShouldBe(0);
        var request = scenario.Actions.ShouldHaveSingleItem();
        request.Message.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe("/api/v1/operations/branding-recovery/reseed-authorization");
        using var body = JsonDocument.Parse(request.Body.ShouldNotBeNull());
        body.RootElement.GetProperty("confirmed").GetBoolean().ShouldBeTrue();
        body.RootElement.GetProperty("expectedSourceEpoch").GetGuid().ShouldBe(Guid.Parse(BrandingRecoveryScenario.Epoch));
        body.RootElement.GetProperty("expectedSourceRevision").GetInt64().ShouldBe(4);
        body.RootElement.GetProperty("eventId").GetGuid().ShouldBe(Guid.Parse(ReseedEvent));
        body.RootElement.GetProperty("targetSourceEpoch").GetGuid().ShouldBe(Guid.Parse(ReseedEpoch));
        body.RootElement.GetProperty("targetSourceRevision").GetInt64().ShouldBe(1);
        body.RootElement.GetProperty("incidentReference").GetString().ShouldBe("INC-42");
        page.Find("[role='status']").TextContent.ShouldContain("Reseed authorized", StringComparison.Ordinal);
        page.Markup.ShouldNotContain("INC-42", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not-a-guid", ReseedEpoch, "1")]
    [InlineData(ReseedEvent, ReseedEpoch, "0")]
    [InlineData(ReseedEvent, "00000000-0000-0000-0000-000000000000", "1")]
    public async Task An_incomplete_reseed_identity_is_rejected_before_any_request(string eventId, string epoch, string revision)
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Recovering);
        var page = Render<BrandingRecovery>();

        // Act
        await page.Find("#branding-reseed-event").InputAsync(new ChangeEventArgs { Value = eventId });
        await page.Find("#branding-reseed-epoch").InputAsync(new ChangeEventArgs { Value = epoch });
        await page.Find("#branding-reseed-revision").InputAsync(new ChangeEventArgs { Value = revision });
        await page.Find("#branding-reseed-incident").InputAsync(new ChangeEventArgs { Value = "INC-42" });
        await page.Find("#branding-reseed-reason").InputAsync(new ChangeEventArgs { Value = "Republish" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm reseed authorization").ClickAsync();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldBe("Enter the reseed event ID, source epoch and a positive source revision.");
        scenario.Actions.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_blank_or_oversized_reason_is_rejected_before_any_request()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Ready);
        var page = Render<BrandingRecovery>();

        // Act
        var limit = page.Find(ReasonSelector).GetAttribute("maxlength");
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm begin recovery").ClickAsync();
        var blank = page.Find("[role='alert']").TextContent;
        await page.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = new string('x', ContractConstants.MaxBrandingRecoveryTextLength + 1) });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm begin recovery").ClickAsync();
        var oversized = page.Find("[role='alert']").TextContent;

        // Assert
        limit.ShouldBe("256");
        blank.ShouldBe("Enter a reason and reference of up to 256 characters.");
        oversized.ShouldBe(blank);
        scenario.Actions.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_lost_response_resends_the_same_confirmed_request()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Ready)
        {
            NextActionFailure = new HttpRequestException("synthetic-private-recovery-detail"),
        };
        var page = Render<BrandingRecovery>();

        // Act
        await page.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = "Projection lost" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm begin recovery").ClickAsync();
        var unknown = page.Find("[role='alert']").TextContent;
        var unknownMarkup = page.Markup;
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Resend same request").ClickAsync();

        // Assert
        unknown.ShouldBe("The request outcome is unknown. You can resend the same confirmed request.");
        unknownMarkup.ShouldNotContain("synthetic-private-recovery-detail", StringComparison.Ordinal);
        unknownMarkup.ShouldNotContain("Projection lost", StringComparison.Ordinal);
        scenario.Actions.Count.ShouldBe(2);
        scenario.Actions.Select(request => request.Body).Distinct().ShouldHaveSingleItem().ShouldNotBeNull();
        page.Find("[role='status']").TextContent.ShouldContain("Recovery began", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refused_start_keeps_the_typed_reason_and_rereads_the_status()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Ready) { ActionStatus = HttpStatusCode.Conflict };
        var page = Render<BrandingRecovery>();

        // Act
        await page.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = "Projection lost" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm begin recovery").ClickAsync();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldBe("The recovery changed, or the projection could not accept this action. Review the current status, then confirm again if the action still applies.");
        var reason = page.Find(ReasonSelector).GetAttribute("value") ?? string.Empty;
        reason.ShouldBe("Projection lost");
        page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm begin recovery");
        scenario.Reads.Count.ShouldBe(2);
        page.Markup.ShouldNotContain("synthetic-private-recovery-detail", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refused_reseed_keeps_the_typed_identity_and_text()
    {
        // Arrange
        const string eventId = "0199f0aa-0000-7000-8000-000000000002";
        const string epoch = "0199f0aa-0000-7000-8000-000000000003";
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Recovering) { ActionStatus = HttpStatusCode.Conflict };
        var page = Render<BrandingRecovery>();

        // Act
        await page.Find("#branding-reseed-event").InputAsync(new ChangeEventArgs { Value = eventId });
        await page.Find("#branding-reseed-epoch").InputAsync(new ChangeEventArgs { Value = epoch });
        await page.Find("#branding-reseed-revision").InputAsync(new ChangeEventArgs { Value = "7" });
        await page.Find("#branding-reseed-incident").InputAsync(new ChangeEventArgs { Value = "INC-42" });
        await page.Find("#branding-reseed-reason").InputAsync(new ChangeEventArgs { Value = "Republish" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm reseed authorization").ClickAsync();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldContain("The recovery changed", StringComparison.Ordinal);
        string[] selectors = ["#branding-reseed-event", "#branding-reseed-epoch", "#branding-reseed-revision", "#branding-reseed-incident", "#branding-reseed-reason"];
        selectors.Select(selector => page.Find(selector).GetAttribute("value")).ShouldBe([eventId, epoch, "7", "INC-42", "Republish"]);
    }

    [Fact]
    public async Task A_start_that_lost_to_another_start_leaves_the_reseed_form_empty()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Ready, BrandingRecoveryScenario.Recovering)
        {
            ActionStatus = HttpStatusCode.Conflict,
        };
        var page = Render<BrandingRecovery>();

        // Act
        await page.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = "Projection lost" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm begin recovery").ClickAsync();

        // Assert
        var reason = page.Find("#branding-reseed-reason").GetAttribute("value") ?? string.Empty;
        reason.ShouldBe(string.Empty);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task A_denied_session_loses_the_recovery_actions(HttpStatusCode status)
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Ready) { ActionStatus = status };
        var page = Render<BrandingRecovery>();

        // Act
        await page.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = "Projection lost" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm begin recovery").ClickAsync();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldBe("Branding recovery is unavailable for this session.");
        page.FindAll("section[aria-label='Begin recovery']").ShouldBeEmpty();
        page.FindAll("section[aria-label='Authorize reseed']").ShouldBeEmpty();
        scenario.Actions.ShouldHaveSingleItem();
    }
}
