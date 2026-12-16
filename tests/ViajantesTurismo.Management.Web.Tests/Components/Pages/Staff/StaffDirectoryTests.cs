using Microsoft.AspNetCore.Authorization;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Staff;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Staff;

[TestScope(TestScope.Component)]
public sealed class StaffDirectoryTests : BunitContext
{
    [Fact]
    public void The_staff_page_requires_the_admin_role()
    {
        // Arrange
        var type = typeof(StaffDirectory);

        // Act
        var policy = type.GetCustomAttributes(typeof(AuthorizeAttribute), false).OfType<AuthorizeAttribute>().ShouldHaveSingleItem();

        // Assert
        policy.Roles.ShouldBe("Admin");
    }

    [Fact]
    public void A_single_admin_registers_on_first_visit_and_sees_one_active_member_without_deactivation()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);

        // Act
        var component = Render<StaffDirectory>();

        // Assert
        component.WaitForAssertion(() => component.Find("[data-active-count]").TextContent.ShouldContain("1 active staff member", StringComparison.Ordinal));
        component.Find("[data-active-count]").TextContent.ShouldContain("completed by the sole member", StringComparison.Ordinal);
        component.FindAll("button").Select(button => button.TextContent).ShouldNotContain("Deactivate");
        scenario.Requests.ShouldBe(["POST /api/v1/staff/initial-member", "GET /api/v1/staff"]);
    }

    [Fact]
    public void The_registration_form_warns_that_only_admins_may_be_registered()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);

        // Act
        var component = Render<StaffDirectory>();

        // Assert
        component.WaitForAssertion(() => component.Find("form"));
        var warning = component.Find("[data-staff-role-warning]");
        warning.TextContent.Trim().ShouldBe(
            "Only register people who hold the Admin role: the directory cannot check roles, and every active member counts toward the two-person control.");
        component.Find("form").GetAttribute("aria-describedby").ShouldBe(warning.Id);
    }

    [Fact]
    public void With_two_members_an_admin_can_deactivate_one()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { Directory = StaffDirectoryScenario.TwoMembers };
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("[data-active-count]").TextContent.ShouldContain("2 active staff members", StringComparison.Ordinal));

        // Act
        component.Find("button[aria-label='Deactivate Bruno']").Click();

        // Assert
        component.WaitForAssertion(() => scenario.Requests.ShouldContain("POST /api/v1/staff/01938a6e-0000-7000-8000-000000000002/deactivate"));
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe("The staff member was deactivated."));
    }

    [Fact]
    public void An_admin_adds_a_member_by_subject_and_display_name()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("#staff-subject"));
        component.Find("#staff-subject").Change("staff-0002");
        component.Find("#staff-name").Change("Bruno");

        // Act
        component.Find("form").Submit();

        // Assert
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe("The staff member was added."));
        scenario.Requests.ShouldContain("POST /api/v1/staff");
    }
}
