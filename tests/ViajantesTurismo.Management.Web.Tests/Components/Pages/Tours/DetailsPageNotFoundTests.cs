using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageNotFoundTests : BunitContext
{
    private readonly TourDetailsScenario _page;

    public DetailsPageNotFoundTests() => _page = new TourDetailsScenario(this);

    [Fact]
    public void An_unknown_tour_is_reported_as_not_found_with_a_way_back()
    {
        // Arrange
        var unknownTour = Guid.NewGuid();

        // Act
        var cut = _page.Render(unknownTour);

        // Assert
        cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.Trim().ShouldBe("Tour not found."));
        cut.Find("a.btn-secondary").GetAttribute("href").ShouldBe("/tours");
        cut.FindAll("button").ShouldBeEmpty();
    }
}
