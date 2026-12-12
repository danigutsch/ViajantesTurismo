using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Tours;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageNotFoundTests : BunitContext
{
    public DetailsPageNotFoundTests()
    {
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IToursApiClient>(new FakeToursApiClient());
        Services.AddSingleton<IBookingsApiClient>(new FakeBookingsApiClient());
        Services.AddSingleton<ICustomersApiClient>(new FakeCustomersApiClient());
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
    }

    [Fact]
    public void An_unknown_tour_is_reported_as_not_found_with_a_way_back()
    {
        // Arrange
        var unknownTour = Guid.NewGuid();

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, unknownTour));

        // Assert
        cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.Trim().ShouldBe("Tour not found."));
        cut.Find("a.btn-secondary").GetAttribute("href").ShouldBe("/tours");
        cut.FindAll("button").ShouldBeEmpty();
    }
}
