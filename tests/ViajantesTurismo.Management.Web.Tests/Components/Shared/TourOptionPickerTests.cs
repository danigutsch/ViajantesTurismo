using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class TourOptionPickerTests : BunitContext
{
    private readonly FakeToursApiClient toursApi = new();
    private readonly RecordingUiFailureReporter failures = new();

    public TourOptionPickerTests()
    {
        Services.AddSingleton<IToursApiClient>(toursApi);
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(failures);
    }

    [Fact]
    public async Task A_forged_choice_is_ignored()
    {
        // Arrange
        Guid? value = null;
        var changes = 0;
        var editContext = new EditContext(new TestFormModel());
        var cut = Render<TourOptionPicker>(parameters => parameters
            .AddCascadingValue(editContext)
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueChanged, EventCallback.Factory.Create<Guid?>(this, _ => changes++))
            .Add(picker => picker.ValueExpression, () => value));
        cut.WaitForAssertion(() => cut.Find("#tourId").HasAttribute("disabled").ShouldBeFalse());

        // Act
        await cut.Find("#tourId").ChangeAsync(new ChangeEventArgs { Value = "not-a-tour" });

        // Assert
        changes.ShouldBe(0);
        editContext.GetValidationMessages().ShouldBeEmpty();
    }

    [Fact]
    public void A_refused_search_is_explained_without_a_failure_report()
    {
        // Arrange
        Guid? value = null;
        toursApi.SetSearchTourOptionsHandler((_, _) => Task.FromResult(
            HttpOutcomeMapper.Status<GetTourOptionsDto>(HttpOutcomeKind.Forbidden, HttpStatusCode.Forbidden)));

        // Act
        var cut = Render<TourOptionPicker>(parameters => parameters
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueExpression, () => value));
        cut.WaitForAssertion(() => cut.Find("[role='alert']"));

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldBe("Tours could not be loaded for booking selection.");
        failures.Reports.ShouldBeEmpty();
    }

    [Fact]
    public void A_selection_without_loaded_details_keeps_a_neutral_label()
    {
        // Arrange
        Guid? value = Guid.NewGuid();

        // Act
        var cut = Render<TourOptionPicker>(parameters => parameters
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueExpression, () => value));
        cut.WaitForAssertion(() => cut.Find("#tourId").HasAttribute("disabled").ShouldBeFalse());

        // Assert
        cut.Find($"#tourId option[value='{value}']").TextContent.ShouldBe("Selected tour");
    }

    [Fact]
    public async Task A_chosen_tour_keeps_its_label_when_a_later_search_no_longer_lists_it()
    {
        // Arrange
        var tour = BuildTourDto(name: "Serra Waters", identifier: "SW-01", startDate: new DateTime(2027, 3, 4, 0, 0, 0, DateTimeKind.Utc));
        toursApi.AddTour(tour);
        Guid? value = null;
        var cut = Render<TourOptionPicker>(parameters => parameters
            .Add(picker => picker.Value, value)
            .Add(picker => picker.ValueExpression, () => value)
            .Add(picker => picker.ValueChanged, EventCallback.Factory.Create<Guid?>(this, chosen => value = chosen)));
        cut.WaitForAssertion(() => cut.FindAll("#tourId option").Count.ShouldBe(2));
        var listedLabel = cut.Find($"#tourId option[value='{tour.Id}']").TextContent;

        // Act
        await cut.Find("#tourId").ChangeAsync(new ChangeEventArgs { Value = tour.Id.ToString() });
        cut.Render(parameters => parameters.Add(picker => picker.Value, value));
        await cut.Find("#tourSearch").InputAsync(new ChangeEventArgs { Value = "No matching choices" });

        // Assert
        value.ShouldBe(tour.Id);
        listedLabel.ShouldContain("Serra Waters · SW-01", StringComparison.Ordinal);
        cut.WaitForAssertion(() => cut.FindAll("#tourId option").ShouldHaveSingleItem(option => option.TextContent == listedLabel));
    }
}
