using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Privacy;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Privacy;

[TestScope(TestScope.Component)]
public sealed class SubjectRequestsFailureTests : BunitContext
{
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "The request was refused")]
    [InlineData(HttpStatusCode.InternalServerError, "The outcome is unknown")]
    public async Task A_refused_or_unknown_action_outcome_is_explained_without_its_detail(HttpStatusCode status, string message)
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Erasure", "Verified"));
        scenario.ActionStatus = status;
        var page = Render<SubjectRequests>();

        // Act
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Request erasure").ClickAsync();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldContain(message, StringComparison.Ordinal);
        page.Markup.ShouldNotContain("synthetic-private-detail", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_forbidden_action_hides_the_open_form()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Erasure", "AwaitingErasureApproval"));
        scenario.ActionStatus = HttpStatusCode.Forbidden;
        var page = Render<SubjectRequests>();

        // Act
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Approve erasure").ClickAsync();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldContain("unavailable for this session", StringComparison.Ordinal);
        page.FindAll("section[aria-label='Open a request']").ShouldBeEmpty();
    }

    [Fact]
    public async Task An_expired_session_during_an_action_or_an_export_is_reported_as_unavailable()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Access", "Verified"));
        var page = Render<SubjectRequests>();

        // Act
        scenario.NextFailure = new UserTokenUnavailableException();
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Deliver export").ClickAsync();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldContain("unavailable for this session", StringComparison.Ordinal);
        page.FindAll("section[aria-label='Access export']").ShouldBeEmpty();
    }

    [Fact]
    public async Task An_expired_session_during_a_submitted_action_is_reported_as_unavailable()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Erasure", "Verified"));
        var page = Render<SubjectRequests>();

        // Act
        scenario.NextFailure = new UserTokenUnavailableException();
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Request erasure").ClickAsync();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldContain("unavailable for this session", StringComparison.Ordinal);
    }

    [Fact]
    public void An_expired_session_while_listing_reports_the_requests_unavailable()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this) { NextFailure = new UserTokenUnavailableException() };

        // Act
        var page = Render<SubjectRequests>();

        // Assert
        page.Find("section[aria-label='Requests']").TextContent.ShouldContain("The requests are unavailable.", StringComparison.Ordinal);
        page.FindAll("section[aria-label='Open a request']").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_conflicting_export_is_explained_and_an_empty_export_says_what_is_missing()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Access", "Completed"));
        scenario.ActionStatus = HttpStatusCode.Conflict;
        var page = Render<SubjectRequests>();
        var completed = page.Find("section[aria-label='Requests']").TextContent;
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Deliver export").ClickAsync();
        var conflict = page.Find("[role='alert']").TextContent;
        scenario.ActionStatus = HttpStatusCode.NoContent;
        scenario.ExportPayload = $$"""
            {"caseId":"{{SubjectRequestsScenario.CaseId}}","subjectCustomerId":"{{SubjectRequestsScenario.CustomerId}}",
             "generatedAt":"2026-11-28T10:00:00Z","documents":[],"bookings":[]}
            """;

        // Act
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Deliver export").ClickAsync();

        // Assert
        completed.ShouldContain("Export delivered 0 time(s)", StringComparison.Ordinal);
        conflict.ShouldContain("The export could not be delivered", StringComparison.Ordinal);
        var export = page.Find("section[aria-label='Access export']").TextContent;
        export.ShouldContain("No customer profile remains for this customer.", StringComparison.Ordinal);
        export.ShouldContain("No bookings name this customer.", StringComparison.Ordinal);
        export.ShouldContain("No generated documents are linked to this customer.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Verification_and_rejection_require_an_opaque_code_and_can_be_cancelled()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Access", "AwaitingVerification"));
        var page = Render<SubjectRequests>();

        // Act
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Verify identity").ClickAsync();
        await page.Find("#subject-request-evidence").InputAsync(new ChangeEventArgs { Value = "seen passport" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm verification").ClickAsync();
        var evidenceError = page.Find("[role='alert']").TextContent;
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Reject").ClickAsync();
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm rejection").ClickAsync();
        var reasonError = page.Find("[role='alert']").TextContent;
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Cancel").ClickAsync();

        // Assert
        evidenceError.ShouldContain("opaque evidence reference", StringComparison.Ordinal);
        reasonError.ShouldContain("opaque reason code", StringComparison.Ordinal);
        scenario.Actions.ShouldBeEmpty();
        page.FindAll("section[aria-label='Reject request']").ShouldBeEmpty();
    }

    [Fact]
    public void A_rejected_case_shows_its_reason_code()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Access", "Rejected", ""","rejectionReasonCode":"withdrawn" """));

        // Act
        var page = Render<SubjectRequests>();

        // Assert
        var table = page.Find("section[aria-label='Requests']").TextContent;
        table.ShouldContain("Rejected", StringComparison.Ordinal);
        table.ShouldContain("Reason withdrawn", StringComparison.Ordinal);
    }
}
