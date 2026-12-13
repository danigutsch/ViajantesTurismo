using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Create;

[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Unit)]
public sealed class CustomerCreationStateGuardTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void A_step_outside_the_wizard_cannot_be_opened(int step)
    {
        // Arrange
        var state = new CustomerCreationState();
        state.NavigateToStep(3);

        // Act
        var act = () => state.NavigateToStep(step);

        // Assert
        act.ShouldThrow<ArgumentOutOfRangeException>();
        state.CurrentStep.ShouldBe(3);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(8, true)]
    [InlineData(9, false)]
    public void Only_wizard_steps_with_data_count_as_completed(int step, bool expected)
    {
        // Arrange
        var state = new CustomerCreationState();
        CustomerCreationStateTestHelper.SeedCompletedState(state);

        // Act
        var completed = state.IsStepCompleted(step);

        // Assert
        completed.ShouldBe(expected);
    }

    [Fact]
    public void A_customer_cannot_be_built_from_an_unfinished_wizard()
    {
        // Arrange
        var state = new CustomerCreationState();
        CustomerCreationStateTestHelper.SeedCompletedState(state);
        state.SetAccommodationPreferences(new AccommodationPreferencesFormModel { RoomType = RoomTypeDto.DoubleOccupancy });

        // Act
        var act = state.ToCreateCustomerDto;

        // Assert
        act.ShouldThrow<InvalidOperationException>().Message.ShouldBe("Cannot create customer DTO: not all steps are completed.");
    }
}
