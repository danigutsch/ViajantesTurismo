using SharedKernel.Testing;
using Index = ViajantesTurismo.Management.Web.Components.Pages.Catalog.Index;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class IndexPageSortTests : BunitContext
{
    private readonly FakeCatalogToursApiClient catalogApi = new();

    public IndexPageSortTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var authorization = AddAuthorization();
        authorization.SetAuthorized("sole-admin");
        authorization.SetRoles("Admin");
        Services.AddSingleton<ICatalogToursApiClient>(catalogApi);
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new Infrastructure.RecordingUiFailureReporter());
    }

    [Theory]
    [InlineData("Identifier", CatalogTourListSort.Identifier)]
    [InlineData("Slug", CatalogTourListSort.Slug)]
    [InlineData("Status", CatalogTourListSort.IsPublished)]
    public void Choosing_a_column_heading_requests_that_sort_and_choosing_it_again_reverses_it(string heading, CatalogTourListSort sort)
    {
        // Arrange
        catalogApi.Tours = [IndexPageTestsHelpers.CreateTour("TOUR-001", "One tour", "one-tour", isPublished: true)];
        var cut = Render<Index>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("TOUR-001", StringComparison.Ordinal));

        // Act
        this.GetNavigationManager().NavigateTo(cut.FindAll("a.col-title").ShouldHaveSingleItem(link => link.TextContent.Trim() == heading).GetAttribute("href").ShouldNotBeNull());
        cut.WaitForAssertion(() => catalogApi.TourPageRequests.Count.ShouldBe(2));
        this.GetNavigationManager().NavigateTo(cut.FindAll("a.col-title").ShouldHaveSingleItem(link => link.TextContent.Trim() == heading).GetAttribute("href").ShouldNotBeNull());

        // Assert
        cut.WaitForAssertion(() => catalogApi.TourPageRequests.Count.ShouldBe(3));
        catalogApi.TourPageRequests[1].ShouldBe((1, sort, false));
        catalogApi.TourPageRequests[2].ShouldBe((1, sort, true));
    }
}
