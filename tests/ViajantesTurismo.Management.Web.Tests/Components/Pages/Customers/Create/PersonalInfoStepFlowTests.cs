using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Create;

[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class PersonalInfoStepFlowTests : BunitContext
{
    private readonly CustomerCreationState state = new();

    public PersonalInfoStepFlowTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(state);
        Services.AddSingleton<ICountryService>(new FakeCountryService());
    }

    [Fact]
    public async Task Returning_to_the_first_step_keeps_the_entered_details_and_continues_to_identification()
    {
        // Arrange
        CustomerCreationStateTestHelper.SeedCompletedState(state);
        var navigation = this.GetNavigationManager();
        var cut = Render<PersonalInfo>();
        var restoredFirstName = cut.Find("input#firstName").GetAttribute("value");
        var openedStep = state.CurrentStep;
        await cut.Find("input#lastName").ChangeAsync("Souza");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        restoredFirstName.ShouldBe("Ana");
        openedStep.ShouldBe(1);
        state.CurrentStep.ShouldBe(2);
        state.PersonalInfo.ShouldNotBeNull().LastName.ShouldBe("Souza");
        navigation.ToBaseRelativePath(navigation.Uri).ShouldBe("customers/create/identification");
    }

    [Fact]
    public async Task Cancelling_the_first_step_returns_to_the_customer_list_without_keeping_details()
    {
        // Arrange
        var navigation = this.GetNavigationManager();
        var cut = Render<PersonalInfo>();
        await cut.Find("input#firstName").ChangeAsync("Ana");

        // Act
        await cut.Find("button.btn-secondary").ClickAsync();

        // Assert
        state.PersonalInfo.ShouldBeNull();
        navigation.ToBaseRelativePath(navigation.Uri).ShouldBe("customers");
    }
}
