using System.Net;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class DispositionHistoryRefusalTests : BunitContext
{
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "at least 15 minutes in the past")]
    [InlineData(HttpStatusCode.Conflict, "at or after the latest watermark")]
    [InlineData(HttpStatusCode.UnsupportedMediaType, "may not have been recorded")]
    [InlineData(HttpStatusCode.TooManyRequests, "Wait a minute")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "may not have been recorded")]
    public async Task A_refused_watermark_says_what_to_do(HttpStatusCode status, string expected)
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this) { Status = status, ValidationField = "completeThrough" };
        var page = Render<DispositionHistory>();

        // Act
        await page.RecordWatermark(DispositionHistoryPageDriver.Point);

        // Assert
        scenario.Requests.ShouldHaveSingleItem();
        page.Find("section[aria-label='Record a watermark'] [role='alert']").TextContent.ShouldContain(expected, StringComparison.Ordinal);
        page.FindAll("[role='status']").ShouldBeEmpty();
        page.Markup.ShouldNotContain(DispositionHistoryScenario.PrivateDetail, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "file", "Send the unmodified export")]
    [InlineData(HttpStatusCode.BadRequest, "entries", "Send the unmodified export")]
    [InlineData(HttpStatusCode.BadRequest, "since", "starts too late for this backup point")]
    [InlineData(HttpStatusCode.BadRequest, "backupPoint", "recovery point from the backup's own metadata")]
    [InlineData(HttpStatusCode.Conflict, "", "Send the newest export")]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, "", "larger than 8 MiB")]
    [InlineData(HttpStatusCode.UnsupportedMediaType, "", "Select the .json export")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "", "malware scanner is unavailable")]
    [InlineData(HttpStatusCode.TooManyRequests, "", "Wait a minute")]
    [InlineData(HttpStatusCode.GatewayTimeout, "", "outcome is unknown")]
    [InlineData(HttpStatusCode.InternalServerError, "", "outcome is unknown")]
    public async Task A_refused_replay_says_what_to_do_without_echoing_the_file(HttpStatusCode status, string field, string expected)
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this) { Status = status, ValidationField = field };
        var page = Render<DispositionHistory>();

        // Act
        await page.Replay(DispositionHistoryPageDriver.Point);

        // Assert
        scenario.Requests.ShouldHaveSingleItem();
        page.Find("section[aria-label='Replay after a restore'] [role='alert']").TextContent.ShouldContain(expected, StringComparison.Ordinal);
        page.FindAll("section[aria-label='Replay summary']").ShouldBeEmpty();
        page.FindAll("[role='status']").ShouldBeEmpty();
        page.Markup.ShouldNotContain(DispositionHistoryScenario.PrivateDetail, StringComparison.Ordinal);
        page.Markup.ShouldNotContain(DispositionHistoryScenario.FileMarker, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.OK, true)]
    public async Task A_session_without_the_permission_loses_every_operation(HttpStatusCode status, bool tokenUnavailable)
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this) { Status = status };
        if (tokenUnavailable)
        {
            scenario.NextFailure = new UserTokenUnavailableException();
        }

        var page = Render<DispositionHistory>();

        // Act
        await page.Replay(DispositionHistoryPageDriver.Point);

        // Assert
        page.Find("[role='alert']").TextContent.ShouldBe("Disposition history operations are unavailable for this session.");
        page.FindAll("button").ShouldBeEmpty();
        page.FindAll("form").ShouldBeEmpty();
        page.FindAll("input").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.OK, true)]
    public async Task A_watermark_refused_for_the_session_removes_every_operation(HttpStatusCode status, bool tokenUnavailable)
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this) { Status = status };
        if (tokenUnavailable)
        {
            scenario.NextFailure = new UserTokenUnavailableException();
        }

        var page = Render<DispositionHistory>();

        // Act
        await page.RecordWatermark(DispositionHistoryPageDriver.Point);

        // Assert
        page.Find("[role='alert']").TextContent.ShouldBe("Disposition history operations are unavailable for this session.");
        page.FindAll("button").ShouldBeEmpty();
        page.FindAll("form").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_replay_that_cannot_reach_the_API_can_be_sent_again()
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this) { NextFailure = new HttpRequestException("synthetic transport failure") };
        var page = Render<DispositionHistory>();
        await page.Replay(DispositionHistoryPageDriver.Point);
        var failure = page.Find("section[aria-label='Replay after a restore'] [role='alert']").TextContent;

        // Act
        page.SelectFile(DispositionHistoryScenario.File);
        await page.Click("Confirm replay");

        // Assert
        failure.ShouldContain("outcome is unknown", StringComparison.Ordinal);
        scenario.Requests.Count.ShouldBe(2);
        page.FindAll("[role='alert']").ShouldBeEmpty();
        page.FindAll("section[aria-label='Replay summary']").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_new_attempt_clears_the_previous_summary_and_messages()
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);
        var page = Render<DispositionHistory>();
        await page.Replay(DispositionHistoryPageDriver.Point);
        scenario.Status = HttpStatusCode.Conflict;

        // Act
        page.SelectFile(DispositionHistoryScenario.File);
        await page.Click("Confirm replay");

        // Assert
        page.FindAll("section[aria-label='Replay summary']").ShouldBeEmpty();
        page.FindAll("[role='status']").ShouldBeEmpty();
        page.FindAll("[role='alert']").ShouldHaveSingleItem();
    }
}
