using System.Net;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class BrandingRecoveryStatusTests : BunitContext
{
    private const string ReasonSelector = "#branding-recovery-begin-reason";
    private const string ReseedEvent = "0199f0aa-0000-7000-8000-00000000000e";
    private const string ReseedEpoch = "0199f0aa-0000-7000-8000-0000000000e2";

    private const string EmptyRecoveringWithAuthorizedReseed = $$$"""
        {"isRecovering":true,"authorizedReseed":{"eventId":"{{{ReseedEvent}}}","sourceEpoch":"{{{ReseedEpoch}}}","sourceRevision":7,"authorizedAt":"2026-11-28T10:30:00Z"}}
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_unreadable_status_offers_no_recovery_action(bool sessionExpired)
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Ready);
        if (sessionExpired)
        {
            scenario.NextReadFailure = new UserTokenUnavailableException();
        }
        else
        {
            scenario.ReadStatus = HttpStatusCode.ServiceUnavailable;
        }

        // Act
        var page = Render<BrandingRecovery>();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldBe("The projection status is unavailable.");
        page.FindAll("section[aria-label='Begin recovery']").ShouldBeEmpty();
        page.FindAll("section[aria-label='Authorize reseed']").ShouldBeEmpty();
        page.FindAll("#branding-recovery-text-help").ShouldBeEmpty();
        page.Find("button").TextContent.Trim().ShouldBe("Refresh status");
        page.Markup.ShouldNotContain("synthetic-private-recovery-detail", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refreshing_an_unreadable_status_restores_the_recovery_actions()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Ready) { ReadStatus = HttpStatusCode.ServiceUnavailable };
        var page = Render<BrandingRecovery>();
        scenario.ReadStatus = HttpStatusCode.OK;

        // Act
        await page.Click("Refresh status");

        // Assert
        page.FindAll("[role='alert']").ShouldBeEmpty();
        page.FindAll("section[aria-label='Begin recovery']").ShouldHaveSingleItem();
        scenario.Reads.Count.ShouldBe(2);
    }

    [Fact]
    public void A_recovering_projection_without_a_watermark_shows_the_authorized_reseed_it_waits_for()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, EmptyRecoveringWithAuthorizedReseed);

        // Act
        var page = Render<BrandingRecovery>();

        // Assert
        var status = page.Find("section[aria-label='Projection status']").TextContent;
        status.ShouldContain("Recovering since —", StringComparison.Ordinal);
        status.ShouldContain("No projection held", StringComparison.Ordinal);
        status.ShouldContain($"Event {ReseedEvent} · epoch {ReseedEpoch} · revision 7 · authorized 2026-11-28 10:30:00Z", StringComparison.Ordinal);
        status.ShouldContain("Document generation from the Branding projection waits", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "Republish")]
    [InlineData("INC-42", "   ")]
    public async Task A_reseed_without_an_incident_reference_or_reason_is_rejected_before_any_request(string incident, string reason)
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Recovering);
        var page = Render<BrandingRecovery>();

        // Act
        await page.FillReseed(ReseedEvent, ReseedEpoch, "1", incident, reason);
        await page.ConfirmReseed();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldBe("Enter a reason and reference of up to 256 characters.");
        scenario.Actions.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_lost_reseed_response_can_be_resent_or_discarded_to_enter_a_new_identity()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Recovering)
        {
            NextActionFailure = new HttpRequestException("synthetic-private-recovery-detail"),
        };
        var page = Render<BrandingRecovery>();
        await page.FillReseed(ReseedEvent, ReseedEpoch, "1", "INC-42", "Republish");
        await page.ConfirmReseed();

        // Act
        var pendingFields = page.FindAll("#branding-reseed-event").Count;
        var buttons = page.FindAll("section[aria-label='Authorize reseed'] button").Select(button => button.TextContent.Trim()).ToArray();
        await page.Click("Discard request");

        // Assert
        pendingFields.ShouldBe(0);
        buttons.ShouldBe(["Resend same request", "Discard request"]);
        page.FindAll("[role='alert']").ShouldBeEmpty();
        var eventField = page.Find("#branding-reseed-event").GetAttribute("value") ?? string.Empty;
        eventField.ShouldBe(string.Empty);
        page.FindAll("button").Select(button => button.TextContent.Trim()).ShouldContain("Confirm reseed authorization");
        scenario.Actions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_discarded_begin_request_returns_to_an_empty_reason()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Ready)
        {
            NextActionFailure = new HttpRequestException("synthetic-private-recovery-detail"),
        };
        var page = Render<BrandingRecovery>();
        await page.EnterBeginReason("Projection lost");
        await page.ConfirmBegin();

        // Act
        await page.Click("Discard request");

        // Assert
        var reason = page.Find(ReasonSelector).GetAttribute("value") ?? string.Empty;
        reason.ShouldBe(string.Empty);
        page.FindAll("[role='alert']").ShouldBeEmpty();
        page.FindAll("button").Select(button => button.TextContent.Trim()).ShouldNotContain("Resend same request");
        scenario.Actions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task An_expired_session_during_an_action_is_treated_as_denied()
    {
        // Arrange
        using var scenario = new BrandingRecoveryScenario(this, BrandingRecoveryScenario.Ready)
        {
            NextActionFailure = new UserTokenUnavailableException(),
        };
        var page = Render<BrandingRecovery>();
        await page.EnterBeginReason("Projection lost");

        // Act
        await page.ConfirmBegin();

        // Assert
        page.ShouldBeDeniedRecovery();
        page.Markup.ShouldNotContain("Projection lost", StringComparison.Ordinal);
    }
}
