using SharedKernel.Testing;
using EditPresentation = ViajantesTurismo.Management.Web.Components.Pages.Catalog.EditPresentation;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class EditPresentationProgressTests : BunitContext
{
    private readonly FakeCatalogToursApiClient catalogApi = new();

    public EditPresentationProgressTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<ICatalogToursApiClient>(catalogApi);
    }

    [Fact]
    public void The_page_says_it_is_loading_until_the_tour_arrives()
    {
        // Arrange
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tour = IndexPageTestsHelpers.CreateTour("TOUR-1", "Draft Tour", "draft-tour", isPublished: false);
        catalogApi.Tours = [tour];
        catalogApi.TourReadGate = gate.Task;

        // Act
        var cut = Render<EditPresentation>(parameters => parameters.Add(component => component.Id, tour.Id));
        var whileLoading = cut.Markup;
        var formsWhileLoading = cut.FindAll("form").Count;
        gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        formsWhileLoading.ShouldBe(0);
        cut.WaitForAssertion(() => cut.Find("#title").GetAttribute("value").ShouldBe("Draft Tour"));
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Fact]
    public void Fields_and_actions_are_unavailable_while_a_save_is_in_flight()
    {
        // Arrange
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tour = IndexPageTestsHelpers.CreateTour("TOUR-1", "Draft Tour", "draft-tour", isPublished: false);
        catalogApi.Tours = [tour];
        var cut = Render<EditPresentation>(parameters => parameters.Add(component => component.Id, tour.Id));
        cut.WaitForAssertion(() => cut.Find("#title").GetAttribute("value").ShouldBe("Draft Tour"));
        cut.Find("#title").Change("Renamed Tour");
        catalogApi.PresentationSaveGate = gate.Task;

        // Act
        var saving = cut.Find("form").SubmitAsync();
        var label = cut.Find("button[type=submit]").TextContent.Trim();
        var submitDisabled = cut.Find("button[type=submit]").HasAttribute("disabled");
        var publishDisabled = cut.Find("#publish").HasAttribute("disabled");
        var titleDisabled = cut.Find("#title").HasAttribute("disabled");
        gate.SetResult();

        // Assert
        label.ShouldBe("Saving...");
        submitDisabled.ShouldBeTrue();
        publishDisabled.ShouldBeTrue();
        titleDisabled.ShouldBeTrue();
        cut.WaitForAssertion(() => cut.Find("button[type=submit]").TextContent.Trim().ShouldBe("Save presentation"));
        saving.IsFaulted.ShouldBeFalse();
        cut.Find("#publish").HasAttribute("disabled").ShouldBeFalse();
        cut.FindAll("#publish-requirement").ShouldBeEmpty();
        catalogApi.Tours.ShouldHaveSingleItem().Title.ShouldBe("Renamed Tour");
    }
}
