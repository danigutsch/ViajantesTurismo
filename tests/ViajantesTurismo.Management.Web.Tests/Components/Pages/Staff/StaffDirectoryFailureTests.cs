using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Staff;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Staff;

[TestScope(TestScope.Component)]
public sealed class StaffDirectoryFailureTests : BunitContext
{
    private const string TwoActiveAndOneInactive = """
        {"activeApproverCount":2,"requiresSecondPerson":true,"members":[
          {"id":"01938a6e-0000-7000-8000-000000000001","subjectId":"admin-0001","displayName":"Ana","role":"Admin","isActive":true,"registeredAt":"2026-11-28T09:00:00Z"},
          {"id":"01938a6e-0000-7000-8000-000000000002","subjectId":"staff-0002","displayName":"Bruno","role":"Admin","isActive":true,"registeredAt":"2026-11-28T09:05:00Z"},
          {"id":"01938a6e-0000-7000-8000-000000000003","subjectId":"staff-0003","displayName":"Carla","role":"Admin","isActive":false,"registeredAt":"2026-11-27T09:05:00Z","deactivatedAt":"2026-11-28T08:00:00Z"}]}
        """;

    [Fact]
    public void An_unreadable_directory_shows_an_alert_and_a_retry_that_reloads_it()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { ReadStatus = HttpStatusCode.ServiceUnavailable };
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe("The staff directory is unavailable."));
        var formWhileUnavailable = component.FindAll("form").Count;
        scenario.ReadStatus = HttpStatusCode.OK;

        // Act
        component.Find("button").Click();

        // Assert
        formWhileUnavailable.ShouldBe(0);
        component.WaitForAssertion(() => component.Find("[data-active-count]").TextContent.ShouldContain("1 active Admin", StringComparison.Ordinal));
        component.Markup.ShouldNotContain("synthetic-private-staff-detail", StringComparison.Ordinal);
        scenario.Requests.ShouldBe(["POST /api/v1/staff/initial-member", "GET /api/v1/staff", "GET /api/v1/staff"]);
    }

    [Fact]
    public void An_expired_session_shows_the_directory_as_unavailable_instead_of_failing_the_page()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { SessionExpired = true };

        // Act
        var component = Render<StaffDirectory>();

        // Assert
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe("The staff directory is unavailable."));
        component.FindAll("table").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_change_that_fails_unexpectedly_leaves_the_form_usable()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);
        var component = Render<StaffDirectory>();
        await component.WaitForElement("#staff-subject").ChangeAsync(new ChangeEventArgs { Value = "staff-0002" });
        await component.Find("#staff-name").ChangeAsync(new ChangeEventArgs { Value = "Bruno" });
        scenario.SessionExpired = true;

        // Act
        var failure = await Record.ExceptionAsync(() => component.Find("form").SubmitAsync());
        component.Render();

        // Assert
        failure.ShouldBeOfType<UserTokenUnavailableException>();
        component.Find("button[type=submit]").HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public void A_blank_subject_or_name_is_reported_without_a_request()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("#staff-subject"));
        component.Find("#staff-subject").Change("staff-0002");
        component.Find("#staff-name").Change("   ");

        // Act
        component.Find("form").Submit();

        // Assert
        var alert = component.Find("[role=alert]");
        alert.TextContent.ShouldBe("Enter a subject identifier and a display name.");
        alert.ClassList.ShouldContain("text-danger");
        scenario.Requests.ShouldNotContain("POST /api/v1/staff");
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "The staff member was not added, because the subject is already registered or the staff directory changed. Check the list, then try again.")]
    [InlineData(HttpStatusCode.InternalServerError, "The staff member could not be added.")]
    public void A_refused_registration_keeps_the_form_and_reports_why(HttpStatusCode status, string message)
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { ChangeStatus = status };
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("#staff-subject"));
        component.Find("#staff-subject").Change("staff-0002");
        component.Find("#staff-name").Change("Bruno");

        // Act
        component.Find("form").Submit();

        // Assert
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe(message));
        component.Find("[role=alert]").ClassList.ShouldContain("text-danger");
        component.Find("#staff-subject").GetAttribute("value").ShouldBe("staff-0002");
        component.Markup.ShouldNotContain("synthetic-private-staff-detail", StringComparison.Ordinal);
    }

    [Fact]
    public void An_inactive_member_is_listed_without_deactivation_and_a_refused_deactivation_is_reported()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { Directory = TwoActiveAndOneInactive, ChangeStatus = HttpStatusCode.Conflict };
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("[data-active-count]").TextContent.ShouldContain("2 active Admins", StringComparison.Ordinal));

        // Act
        component.Find("button[aria-label='Deactivate Bruno']").Click();
        component.Find("#deactivation-reason").Change(nameof(StaffDeactivationReasonDto.LeftTheCompany));
        component.Find("form[data-deactivation]").Submit();

        // Assert
        component.Find("tr[data-member='01938a6e-0000-7000-8000-000000000003']").TextContent.ShouldContain("Inactive", StringComparison.Ordinal);
        component.FindAll("button[aria-label='Deactivate Carla']").ShouldBeEmpty();
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe("The staff member was not deactivated, because the staff directory changed or this is the last active Admin. Check the list, then try again."));
        scenario.Requests.Count(request => request == "GET /api/v1/staff").ShouldBe(2);
    }
}
