using SharedKernel.Testing;
using PublicContent = ViajantesTurismo.Management.Web.Components.Pages.Catalog.PublicContent;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class PublicContentLoadingTests : BunitContext
{
    private readonly FakePublicContentApiClient publicContentApi = new();

    public PublicContentLoadingTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IPublicContentApiClient>(publicContentApi);
    }

    [Fact]
    public void The_overview_says_it_is_loading_until_the_entries_arrive()
    {
        // Arrange
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        publicContentApi.Content = [PublicContentTestsHelpers.CreateContent("home.hero")];
        publicContentApi.PageGates.Enqueue(gate.Task);

        // Act
        var cut = Render<PublicContent>();
        var whileLoading = cut.Find("section[aria-labelledby='content-list-heading']").TextContent;
        gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        cut.WaitForAssertion(() => cut.Find("button.list-group-item").TextContent.ShouldContain("home.hero", StringComparison.Ordinal));
        cut.Find("section[aria-labelledby='content-list-heading']").TextContent.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Fact]
    public void An_overview_page_answered_after_a_newer_page_was_requested_is_discarded()
    {
        // Arrange
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        publicContentApi.Content =
        [
            .. Enumerable.Range(0, PublicContentOverviewPageDto.ItemsPerPage + 1).Select(index => PublicContentTestsHelpers.CreateContent($"catalog.entry.{index:D4}"))
        ];
        publicContentApi.PageGates.Enqueue(gate.Task);
        var cut = Render<PublicContent>();
        this.GetNavigationManager().NavigateTo("/catalog/content?page=2");
        cut.WaitForAssertion(() => cut.FindAll("button.list-group-item").Count.ShouldBe(1));

        // Act
        gate.SetResult();

        // Assert
        cut.WaitForAssertion(() => publicContentApi.PageGates.ShouldBeEmpty());
        cut.FindAll("button.list-group-item").ShouldHaveSingleItem().TextContent.ShouldContain($"catalog.entry.{PublicContentOverviewPageDto.ItemsPerPage:D4}", StringComparison.Ordinal);
        publicContentApi.PageRequests.ShouldBe([null, "2"]);
    }

    [Fact]
    public void Rendering_the_same_overview_page_again_does_not_read_it_twice()
    {
        // Arrange
        publicContentApi.Content = [PublicContentTestsHelpers.CreateContent("home.hero")];
        var cut = Render<PublicContent>();
        cut.WaitForAssertion(() => cut.Find("button.list-group-item"));

        // Act
        cut.Render();

        // Assert
        publicContentApi.PageRequests.Count.ShouldBe(1);
        cut.FindAll("button.list-group-item").Count.ShouldBe(1);
    }

    [Fact]
    public void The_form_buttons_are_unavailable_while_a_save_is_in_flight()
    {
        // Arrange
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        publicContentApi.Content = [PublicContentTestsHelpers.CreateContent("home.hero")];
        publicContentApi.SaveGate = gate.Task;
        var cut = Render<PublicContent>();
        cut.WaitForAssertion(() => cut.Find("button.list-group-item"));
        cut.Find("button.list-group-item").Click();
        cut.WaitForAssertion(() => cut.Find("#content-key").GetAttribute("value").ShouldBe("home.hero"));

        // Act
        var saving = cut.Find("form").SubmitAsync();
        var submit = cut.Find("button[type=submit]");
        var label = submit.TextContent.Trim();
        var disabled = cut.FindAll("form button").Count(button => button.HasAttribute("disabled"));
        gate.SetResult();

        // Assert
        label.ShouldBe("Saving...");
        disabled.ShouldBe(3);
        cut.WaitForAssertion(() => cut.Find("button[type=submit]").TextContent.Trim().ShouldBe("Save content"));
        saving.IsFaulted.ShouldBeFalse();
        cut.Find("[role=status].alert-success").TextContent.ShouldBe("Public content saved.");
    }
}
