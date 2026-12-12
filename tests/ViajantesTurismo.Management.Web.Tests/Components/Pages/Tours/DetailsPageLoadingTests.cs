using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Tours;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageLoadingTests : BunitContext
{
    private readonly FakeToursApiClient _fakeToursApi = new();
    private readonly Dictionary<Guid, TaskCompletionSource<HttpOutcome<GetTourDto>>> _gates = [];
    private readonly List<Guid> _reads = [];

    public DetailsPageLoadingTests()
    {
        Services.AddSingleton(TimeProvider.System);
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IToursApiClient>(_fakeToursApi);
        Services.AddSingleton<IBookingsApiClient>(new FakeBookingsApiClient());
        Services.AddSingleton<ICustomersApiClient>(new FakeCustomersApiClient());
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        _fakeToursApi.SetGetTourByIdHandler((id, _) =>
        {
            _reads.Add(id);
            var gate = new TaskCompletionSource<HttpOutcome<GetTourDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
            _gates[id] = gate;
            return gate.Task;
        });
    }

    [Fact]
    public void The_page_says_it_is_loading_until_the_tour_arrives()
    {
        // Arrange
        var tour = BuildTourDto(name: "Gated Tour");

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, tour.Id));
        var whileLoading = cut.Markup;
        _gates[tour.Id].SetResult(HttpOutcomeMapper.Succeeded(System.Net.HttpStatusCode.OK, tour));

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        whileLoading.ShouldNotContain("Gated Tour", StringComparison.Ordinal);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Gated Tour", StringComparison.Ordinal));
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Fact]
    public void A_tour_answered_after_another_tour_was_opened_is_discarded()
    {
        // Arrange
        var first = BuildTourDto(name: "First Tour");
        var second = BuildTourDto(name: "Second Tour");
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, first.Id));
        cut.Render(parameters => parameters.Add(page => page.Id, second.Id));
        _gates[second.Id].SetResult(HttpOutcomeMapper.Succeeded(System.Net.HttpStatusCode.OK, second));
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Second Tour", StringComparison.Ordinal));

        // Act
        _gates[first.Id].SetResult(HttpOutcomeMapper.Status<GetTourDto>(HttpOutcomeKind.NotFound, System.Net.HttpStatusCode.NotFound));
        cut.Render();

        // Assert
        cut.Markup.ShouldContain("Second Tour", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Tour not found.", StringComparison.Ordinal);
        _reads.ShouldBe([first.Id, second.Id]);
    }
}
