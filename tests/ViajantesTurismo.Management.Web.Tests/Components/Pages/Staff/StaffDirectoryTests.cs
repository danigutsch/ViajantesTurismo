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
        component.WaitForAssertion(() => component.Find("[data-active-count]").TextContent.ShouldContain("1 active Admin", StringComparison.Ordinal));
        component.Find("[data-active-count]").TextContent.ShouldContain("completed by the sole Admin", StringComparison.Ordinal);
        component.FindAll("button").Select(button => button.TextContent).ShouldNotContain("Deactivate");
        scenario.Requests.ShouldBe(["POST /api/v1/staff/initial-member", "GET /api/v1/staff"]);
    }

    [Fact]
    public void The_registration_form_no_longer_warns_and_explains_that_only_admins_count()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);

        // Act
        var component = Render<StaffDirectory>();

        // Assert
        component.WaitForAssertion(() => component.Find("form"));
        component.FindAll("[data-staff-role-warning]").ShouldBeEmpty();
        var note = component.Find("#add-staff-note");
        note.TextContent.ShouldContain("Only Admins count toward two-person controls", StringComparison.Ordinal);
        component.Find("form").GetAttribute("aria-describedby").ShouldBe(note.Id);
    }

    [Fact]
    public void The_role_selector_offers_every_role_and_defaults_to_the_least_privileged_one()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);

        // Act
        var component = Render<StaffDirectory>();

        // Assert
        component.WaitForAssertion(() => component.Find("#staff-role"));
        component.FindAll("#staff-role option").Select(option => option.TextContent).ShouldBe(["Admin", "Operator", "Reader"]);
        component.Find("#staff-role").GetAttribute("value").ShouldBe("Operator");
    }

    [Fact]
    public void The_directory_lists_each_role_and_a_sole_admin_with_an_operator_and_a_reader_needs_no_second_person()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { Directory = StaffDirectoryScenario.AdminWithOperatorAndReader };

        // Act
        var component = Render<StaffDirectory>();

        // Assert
        component.WaitForAssertion(() => component.Find("[data-active-count]").TextContent.ShouldContain("1 active Admin", StringComparison.Ordinal));
        component.Find("[data-active-count]").TextContent.ShouldContain("completed by the sole Admin", StringComparison.Ordinal);
        component.FindAll("[data-member-role]").Select(cell => cell.TextContent).ShouldBe(["Admin", "Operator", "Reader"]);
        component.FindAll("button").Select(button => button.GetAttribute("aria-label")).Where(label => label is not null)
            .ShouldBe(["Change the role of Bruno", "Deactivate Bruno", "Change the role of Carla", "Deactivate Carla"]);
    }

    [Fact]
    public void An_admin_adds_an_admin_after_choosing_the_role()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("#staff-role"));
        component.Find("#staff-subject").Change("staff-0002");
        component.Find("#staff-name").Change("Bruno");
        component.Find("#staff-role").Change("Admin");
        component.Find("#staff-role-confirmed").Change(true);

        // Act
        component.Find("form").Submit();

        // Assert
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe("The staff member was added."));
        scenario.RegisteredRoles.ShouldBe([StaffRoleDto.Admin]);
        scenario.RegisteredConfirmations.ShouldBe([true]);
    }

    [Fact]
    public void An_admin_is_not_registered_until_the_role_is_confirmed_at_the_identity_provider()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("#staff-role"));
        component.Find("#staff-subject").Change("staff-0002");
        component.Find("#staff-name").Change("Bruno");
        component.Find("#staff-role").Change("Admin");

        // Act
        component.Find("form").Submit();

        // Assert
        component.Find("[role=alert]").TextContent.ShouldBe("Confirm that the person holds the Admin role at the identity provider.");
        scenario.RegisteredRoles.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Operator")]
    [InlineData("Reader")]
    public void The_confirmation_is_offered_only_while_the_admin_role_is_chosen(string role)
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("#staff-role"));

        // Act
        component.Find("#staff-role").Change(role);

        // Assert
        component.FindAll("#staff-role-confirmed").ShouldBeEmpty();
    }

    [Fact]
    public void An_admin_promotes_an_operator_after_confirming_the_role_at_the_identity_provider()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { Directory = StaffDirectoryScenario.AdminWithOperatorAndReader };
        var component = Render<StaffDirectory>();
        component.WaitForElement("button[aria-label='Change the role of Bruno']").Click();
        component.Find("#change-role").Change("Admin");
        component.Find("#change-role-confirmed").Change(true);

        // Act
        component.Find("form[data-role-change]").Submit();

        // Assert
        component.WaitForAssertion(() => scenario.Requests.ShouldContain("POST /api/v1/staff/01938a6e-0000-7000-8000-000000000002/role"));
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe("The role was changed."));
        var change = scenario.RoleChanges.ShouldHaveSingleItem();
        change.Role.ShouldBe(StaffRoleDto.Admin);
        change.RoleConfirmed.ShouldBeTrue();
    }

    [Fact]
    public void A_promotion_to_admin_without_the_confirmation_sends_nothing()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { Directory = StaffDirectoryScenario.AdminWithOperatorAndReader };
        var component = Render<StaffDirectory>();
        component.WaitForElement("button[aria-label='Change the role of Bruno']").Click();
        component.Find("#change-role").Change("Admin");

        // Act
        component.Find("form[data-role-change]").Submit();

        // Assert
        component.Find("[role=alert]").TextContent.ShouldBe("Confirm that the person holds the Admin role at the identity provider.");
        scenario.RoleChanges.ShouldBeEmpty();
    }

    [Fact]
    public void A_demotion_needs_no_confirmation_and_the_sole_admin_cannot_be_changed()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { Directory = StaffDirectoryScenario.TwoMembers };
        var component = Render<StaffDirectory>();
        component.WaitForElement("button[aria-label='Change the role of Bruno']").Click();
        component.Find("#change-role").Change("Reader");

        // Act
        component.Find("form[data-role-change]").Submit();

        // Assert
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe("The role was changed."));
        scenario.RoleChanges.ShouldHaveSingleItem().Role.ShouldBe(StaffRoleDto.Reader);
    }

    [Fact]
    public void The_sole_admin_has_no_role_change_while_other_members_do()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { Directory = StaffDirectoryScenario.AdminWithOperatorAndReader };

        // Act
        var component = Render<StaffDirectory>();

        // Assert
        component.WaitForAssertion(() => component.Find("button[aria-label='Change the role of Bruno']"));
        component.FindAll("button[aria-label='Change the role of Ana']").ShouldBeEmpty();
    }

    [Fact]
    public void With_two_members_an_admin_can_deactivate_one()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { Directory = StaffDirectoryScenario.TwoMembers };
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("[data-active-count]").TextContent.ShouldContain("2 active Admins", StringComparison.Ordinal));

        // Act
        component.Find("button[aria-label='Deactivate Bruno']").Click();
        component.Find("#deactivation-reason").Change(StaffDeactivationReasonDto.SecurityConcern.ToString());
        component.Find("form[data-deactivation]").Submit();

        // Assert
        component.WaitForAssertion(() => scenario.Requests.ShouldContain("POST /api/v1/staff/01938a6e-0000-7000-8000-000000000002/deactivate"));
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe("The staff member was deactivated."));
    }

    [Fact]
    public void A_member_is_not_deactivated_until_a_reason_is_chosen()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this) { Directory = StaffDirectoryScenario.TwoMembers };
        var component = Render<StaffDirectory>();
        component.WaitForAssertion(() => component.Find("[data-active-count]").TextContent.ShouldContain("2 active Admins", StringComparison.Ordinal));
        component.Find("button[aria-label='Deactivate Bruno']").Click();

        // Act
        component.Find("form[data-deactivation]").Submit();

        // Assert
        component.WaitForAssertion(() => component.Find("[role=alert]").TextContent.ShouldBe("Choose why the staff member is deactivated."));
        scenario.Requests.ShouldNotContain(request => request.EndsWith("/deactivate", StringComparison.Ordinal));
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
        scenario.RegisteredRoles.ShouldBe([StaffRoleDto.Operator]);
    }
}
