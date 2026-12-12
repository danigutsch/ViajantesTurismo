using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Privacy;
using ViajantesTurismo.Management.Web.Components.Pages.Staff;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Privacy;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Staff;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class HttpBackedPageLoadingStateTests : BunitContext
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [Fact]
    public void The_staff_directory_says_it_is_loading_until_the_directory_arrives()
    {
        // Arrange
        using var scenario = new StaffDirectoryScenario(this);
        HeldApi.HoldRegistered<IStaffDirectoryApiClient>(Services, _gate.Task);

        // Act
        var page = Render<StaffDirectory>();
        var whileLoading = page.Find("[role='status']").TextContent;
        var countsWhileLoading = page.FindAll("[data-active-count]").Count;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldBe("Loading staff…");
        countsWhileLoading.ShouldBe(0);
        page.WaitForAssertion(() => page.Find("[data-active-count]").TextContent.ShouldContain("1 active staff member", StringComparison.Ordinal));
        page.Markup.ShouldNotContain("Loading staff…", StringComparison.Ordinal);
    }

    [Fact]
    public void The_subject_requests_say_they_are_loading_until_the_list_arrives()
    {
        // Arrange
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Access", "Verified"));
        HeldApi.HoldRegistered<ISubjectRequestApiClient>(Services, _gate.Task);

        // Act
        var page = Render<SubjectRequests>();
        var whileLoading = page.Find("section[aria-label='Requests']").TextContent;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading the requests…", StringComparison.Ordinal);
        whileLoading.ShouldNotContain("Identity verified", StringComparison.Ordinal);
        page.WaitForAssertion(() => page.Find("section[aria-label='Requests']").TextContent.ShouldContain("Identity verified", StringComparison.Ordinal));
        page.Markup.ShouldNotContain("Loading the requests…", StringComparison.Ordinal);
    }

    [Fact]
    public void A_request_status_this_page_does_not_know_is_shown_as_the_API_sent_it()
    {
        // Arrange
        _gate.SetResult();
        using var scenario = new SubjectRequestsScenario(this, SubjectRequestsScenario.List("Access", "Archived"));

        // Act
        var page = Render<SubjectRequests>();

        // Assert
        page.WaitForAssertion(() => page.Find("section[aria-label='Requests']").TextContent.ShouldContain("Archived", StringComparison.Ordinal));
        page.FindAll("section[aria-label='Requests'] [role='alert']").ShouldBeEmpty();
    }
}
