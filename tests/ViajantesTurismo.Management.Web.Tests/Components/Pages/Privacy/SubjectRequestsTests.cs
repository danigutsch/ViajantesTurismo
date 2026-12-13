using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Privacy;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Privacy;

[TestScope(TestScope.Component)]
public sealed class SubjectRequestsTests : BunitContext
{
    [Fact]
    public void Subject_requests_require_only_the_admin_role()
    {
        // Arrange
        var type = typeof(SubjectRequests);

        // Act
        var policy = type.GetCustomAttributes(typeof(AuthorizeAttribute), false).OfType<AuthorizeAttribute>().ShouldHaveSingleItem();

        // Assert
        policy.Roles.ShouldBe("Admin");
    }

    [Fact]
    public async Task An_admin_opens_a_request_with_the_customer_and_an_opaque_reference_only()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List());
        var page = Render<SubjectRequests>();

        // Act
        await page.Find("#subject-request-kind").ChangeAsync(new ChangeEventArgs { Value = "Erasure" });
        await page.Find("#subject-request-customer").InputAsync(new ChangeEventArgs { Value = SubjectRequestsScenario.CustomerId });
        await page.Find("#subject-request-reference").InputAsync(new ChangeEventArgs { Value = "case:2026-0001" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Open request").ClickAsync();

        // Assert
        var request = scenario.Actions.ShouldHaveSingleItem();
        request.Message.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe("/api/v1/privacy/subject-requests");
        using var body = JsonDocument.Parse(request.Body.ShouldNotBeNull());
        body.RootElement.GetProperty("kind").GetString().ShouldBe("Erasure");
        body.RootElement.GetProperty("subjectCustomerId").GetString().ShouldBe(SubjectRequestsScenario.CustomerId);
        body.RootElement.GetProperty("caseReference").GetString().ShouldBe("case:2026-0001");
        body.RootElement.GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
        page.Find("[role='status']").TextContent.ShouldContain("The request was opened", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_reference_that_is_not_an_opaque_code_is_refused_before_sending()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List());
        var page = Render<SubjectRequests>();

        // Act
        await page.Find("#subject-request-customer").InputAsync(new ChangeEventArgs { Value = SubjectRequestsScenario.CustomerId });
        await page.Find("#subject-request-reference").InputAsync(new ChangeEventArgs { Value = "jane@example.test" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Open request").ClickAsync();

        // Assert
        scenario.Actions.ShouldBeEmpty();
        page.Find("[role='alert']").TextContent.ShouldContain("opaque case reference", StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_admin_verifies_the_identity_with_a_method_and_an_evidence_reference()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(
            this, SubjectRequestsScenario.List("Access", "AwaitingVerification"), SubjectRequestsScenario.List("Access", "Verified"));
        var page = Render<SubjectRequests>();

        // Act
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Verify identity").ClickAsync();
        await page.Find("#subject-request-method").ChangeAsync(new ChangeEventArgs { Value = "IdentityDocumentSighted" });
        await page.Find("#subject-request-evidence").InputAsync(new ChangeEventArgs { Value = "evidence:rs-42" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm verification").ClickAsync();

        // Assert
        var request = scenario.Actions.ShouldHaveSingleItem();
        request.Message.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe($"/api/v1/privacy/subject-requests/{SubjectRequestsScenario.CaseId}/identity-verification");
        using var body = JsonDocument.Parse(request.Body.ShouldNotBeNull());
        body.RootElement.GetProperty("method").GetString().ShouldBe("IdentityDocumentSighted");
        body.RootElement.GetProperty("verificationReference").GetString().ShouldBe("evidence:rs-42");
        page.Find("section[aria-label='Requests']").TextContent.ShouldContain("Identity verified", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_sole_admin_requests_an_erasure_and_sees_what_was_erased_and_kept()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(
            this,
            SubjectRequestsScenario.List("Erasure", "Verified"),
            SubjectRequestsScenario.List("Erasure", "Completed",
                ""","erasureApprovedBy":"admin-1","erasureApprovalActiveStaffCount":1,"erasedDraftRevisionCount":2,"retainedFinalizedRevisionCount":1"""));
        var page = Render<SubjectRequests>();

        // Act
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Request erasure").ClickAsync();

        // Assert
        scenario.Actions.ShouldHaveSingleItem().Message.RequestUri.ShouldNotBeNull().AbsolutePath
            .ShouldBe($"/api/v1/privacy/subject-requests/{SubjectRequestsScenario.CaseId}/erasure");
        var table = page.Find("section[aria-label='Requests']").TextContent;
        table.ShouldContain("2 draft revisions erased, 0 booking notes cleared, 1 finalized revisions kept", StringComparison.Ordinal);
        table.ShouldContain("with 1 active staff", StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_two_active_members_a_refused_self_approval_explains_the_second_person_rule()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Erasure", "AwaitingErasureApproval"));
        scenario.ActionStatus = HttpStatusCode.Conflict;
        var page = Render<SubjectRequests>();

        // Act
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Approve erasure").ClickAsync();

        // Assert
        scenario.Actions.ShouldHaveSingleItem().Message.RequestUri.ShouldNotBeNull().AbsolutePath
            .ShouldBe($"/api/v1/privacy/subject-requests/{SubjectRequestsScenario.CaseId}/erasure/approval");
        page.Find("[role='alert']").TextContent.ShouldContain("a different member approves an erasure", StringComparison.Ordinal);
        page.Markup.ShouldNotContain("synthetic-private-detail", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refused_erasure_names_the_hold_and_a_rejection_sends_only_a_reason_code()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(
            this, SubjectRequestsScenario.List("Erasure", "Refused", ""","refusalReason":"DispositionHold" """),
            SubjectRequestsScenario.List("Access", "AwaitingVerification"));
        var page = Render<SubjectRequests>();
        var refused = page.Find("section[aria-label='Requests']").TextContent;
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Refresh").ClickAsync();

        // Act
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Reject").ClickAsync();
        await page.Find("#subject-request-rejection").InputAsync(new ChangeEventArgs { Value = "identity-not-confirmed" });
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm rejection").ClickAsync();

        // Assert
        refused.ShouldContain("A document hold applies; nothing was erased.", StringComparison.Ordinal);
        var request = scenario.Actions.ShouldHaveSingleItem();
        request.Message.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe($"/api/v1/privacy/subject-requests/{SubjectRequestsScenario.CaseId}/rejection");
        using var body = JsonDocument.Parse(request.Body.ShouldNotBeNull());
        body.RootElement.GetProperty("reasonCode").GetString().ShouldBe("identity-not-confirmed");
    }

    [Fact]
    public async Task A_verified_access_request_delivers_the_export_and_lists_its_documents()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Access", "Verified"));
        var page = Render<SubjectRequests>();

        // Act
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Deliver export").ClickAsync();

        // Assert
        scenario.Actions.ShouldHaveSingleItem().Message.RequestUri.ShouldNotBeNull().AbsolutePath
            .ShouldBe($"/api/v1/privacy/subject-requests/{SubjectRequestsScenario.CaseId}/access-export");
        var export = page.Find("section[aria-label='Access export']").TextContent;
        export.ShouldContain("BookingConfirmationContract revision 1", StringComparison.Ordinal);
        export.ShouldContain("Finalized", StringComparison.Ordinal);
        export.ShouldContain("Ana Silva", StringComparison.Ordinal);
        export.ShouldContain("Companion · notes withheld · financial records restricted", StringComparison.Ordinal);
        export.ShouldContain("emergency contact and companion identify other people", StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_list_says_that_no_requests_are_recorded()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List());

        // Act
        var page = Render<SubjectRequests>();

        // Assert
        page.FindAll("section[aria-label='Open a request']").ShouldHaveSingleItem();
        page.Find("section[aria-label='Requests']").TextContent.ShouldContain("No requests are recorded.", StringComparison.Ordinal);
    }

    [Fact]
    public void A_forbidden_session_hides_the_open_form_and_the_list()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this) { ListStatus = HttpStatusCode.Forbidden };

        // Act
        var page = Render<SubjectRequests>();

        // Assert
        page.FindAll("section[aria-label='Open a request']").ShouldBeEmpty();
        page.Find("section[aria-label='Requests']").TextContent.ShouldContain("The requests are unavailable.", StringComparison.Ordinal);
    }

    [Fact]
    public void A_completed_customer_erasure_shows_what_was_anonymized_cleared_kept_and_restricted()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(
            this,
            SubjectRequestsScenario.List("Erasure", "Completed",
                ""","customerAnonymized":true,"erasedDraftRevisionCount":0,"erasedBookingNoteCount":2,"retainedFinalizedRevisionCount":1,"restrictedFinancialRecordCount":3,"erasureApprovedBy":"staff-2","erasureApprovalActiveStaffCount":2"""));

        // Act
        var page = Render<SubjectRequests>();
        var completed = page.Find("section[aria-label='Requests']").TextContent;

        // Assert
        completed.ShouldContain("Customer anonymized, 0 draft revisions erased, 2 booking notes cleared", StringComparison.Ordinal);
        completed.ShouldContain("3 financial records restricted · approved by staff-2 with 2 active staff", StringComparison.Ordinal);
    }

    [Fact]
    public void An_active_booking_refusal_explains_that_nothing_was_erased()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Erasure", "Refused", ""","refusalReason":"ActiveBooking" """));

        // Act
        var page = Render<SubjectRequests>();

        // Assert
        page.Find("section[aria-label='Requests']").TextContent.ShouldContain("A pending or confirmed booking still needs the data", StringComparison.Ordinal);
    }
}
