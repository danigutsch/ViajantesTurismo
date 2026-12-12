using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Edit = ViajantesTurismo.Management.Web.Components.Pages.Tours.Edit;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class EditPageFlowTests : BunitContext
{
    private readonly FakeToursApiClient _fakeToursApi = new();
    private readonly ManualTimeProvider _clock = new();

    public EditPageFlowTests()
    {
        Services.AddSingleton<IToursApiClient>(_fakeToursApi);
        Services.AddSingleton<TimeProvider>(_clock);
    }

    [Fact]
    public void The_page_says_it_is_loading_until_the_tour_arrives()
    {
        // Arrange
        var tour = BuildTourDto(name: "Gated Tour");
        var gate = new TaskCompletionSource<HttpOutcome<GetTourDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _fakeToursApi.SetGetTourByIdHandler((_, _) => gate.Task);

        // Act
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, tour.Id));
        var whileLoading = cut.Markup;
        var formsWhileLoading = cut.FindAll("form").Count;
        gate.SetResult(HttpOutcomeMapper.Succeeded(System.Net.HttpStatusCode.OK, tour));

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        formsWhileLoading.ShouldBe(0);
        cut.WaitForAssertion(() => cut.Find("input#name").GetAttribute("value").ShouldBe("Gated Tour"));
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_saved_tour_opens_its_details_after_the_announced_delay()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, tour.Id));
        cut.WaitForAssertion(() => cut.Find("input#identifier"));
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Updated Tour"));

        // Act
        var saving = cut.Find("form").SubmitAsync();
        cut.WaitForAssertion(() => cut.Find(".alert-success"));
        var locationWhileWaiting = this.GetNavigationManager().Uri;
        _clock.Advance(TimeSpan.FromSeconds(3));
        await saving.WaitAsync(TimeSpan.FromSeconds(1), Xunit.TestContext.Current.CancellationToken);

        // Assert
        locationWhileWaiting.EndsWith($"/tours/{tour.Id}", StringComparison.Ordinal).ShouldBeFalse();
        this.GetNavigationManager().Uri.ShouldEndWith($"/tours/{tour.Id}", StringComparison.Ordinal);
    }

    [Fact]
    public async Task After_cancelling_the_redirect_the_details_button_opens_the_tour()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, tour.Id));
        cut.WaitForAssertion(() => cut.Find("input#identifier"));
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Updated Tour"));
        var saving = cut.Find("form").SubmitAsync();
        cut.WaitForAssertion(() => cut.Find(".alert-info"));
        await cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Cancel").ClickAsync();
        await saving;
        var locationAfterCancel = this.GetNavigationManager().Uri;

        // Act
        await cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Go to Details").ClickAsync();

        // Assert
        locationAfterCancel.EndsWith($"/tours/{tour.Id}", StringComparison.Ordinal).ShouldBeFalse();
        this.GetNavigationManager().Uri.ShouldEndWith($"/tours/{tour.Id}", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_tour_that_ends_before_it_starts_is_not_saved()
    {
        // Arrange
        var tour = await EditPageTestsHelper.CreateTestTour(_fakeToursApi);
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, tour.Id));
        cut.WaitForAssertion(() => cut.Find("input#identifier"));
        await cut.InvokeAsync(() => cut.Find("input#name").Change("Never Saved"));
        await cut.InvokeAsync(() => cut.Find("input#endDate").Change("2024-05-01"));

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.FindAll(".validation-message").ShouldNotBeEmpty();
        cut.FindAll(".alert-success").ShouldBeEmpty();
        var stored = await _fakeToursApi.GetTourById(tour.Id, Xunit.TestContext.Current.CancellationToken);
        stored.Value.ShouldNotBeNull().Name.ShouldBe("Cuba Adventure");
    }
}
