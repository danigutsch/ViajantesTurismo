using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Staff;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Covers the add-staff-member form when it is sent again after the reply to an earlier attempt was lost.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class StaffMemberRepeatedCreateTests : BunitContext
{
    public StaffMemberRepeatedCreateTests()
    {
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
    }

    [Fact]
    public async Task A_member_sent_again_without_changes_is_reported_as_added()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<StaffDirectory>();
        await cut.WaitForElement("#staff-subject").ChangeAsync("staff-0002");
        await cut.Find("#staff-name").ChangeAsync("Bruno");
        api.LosesNextReply = true;
        await cut.Find("form").SubmitAsync();

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldBe("The staff member was added.");
        cut.Find("#staff-name").GetAttribute("value").ShouldBe(string.Empty);
    }

    [Fact]
    public async Task A_member_changed_before_it_is_sent_again_links_to_the_saved_member()
    {
        // Arrange
        using var api = new LostReplyAdminApi(this);
        var cut = Render<StaffDirectory>();
        await cut.WaitForElement("#staff-subject").ChangeAsync("staff-0002");
        await cut.Find("#staff-name").ChangeAsync("Bruno");
        api.LosesNextReply = true;
        await cut.Find("form").SubmitAsync();
        await cut.Find("#staff-name").ChangeAsync("Bruna");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        var rowId = $"staff-member-{api.OnlyRecord()["id"]}";
        var notice = cut.Find("[role='alert']");
        notice.TextContent.ShouldContain("An earlier version of this staff member was saved. Your latest changes are not saved.", StringComparison.Ordinal);
        notice.QuerySelector("a").ShouldNotBeNull().TextContent.ShouldBe("Go to the saved staff member");
        notice.QuerySelector("a").ShouldNotBeNull().GetAttribute("href").ShouldBe($"/staff#{rowId}");
        notice.QuerySelector("a").ShouldNotBeNull().HasAttribute("target").ShouldBeFalse();
        cut.Find($"#{rowId}").TextContent.ShouldContain("Bruno", StringComparison.Ordinal);
        cut.Find("#staff-subject").GetAttribute("value").ShouldBe("staff-0002");
        cut.Find("#staff-name").GetAttribute("value").ShouldBe("Bruna");
    }
}
