using SharedKernel.Testing;

namespace ViajantesTurismo.Management.WebTests.Components.Shared;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class CustomerSelectorDismissalTests : BunitContext
{
    [Fact]
    public async Task Leaving_the_search_field_closes_the_choices()
    {
        // Arrange
        var customers = new List<GetCustomerDto> { BuildCustomerDto() };
        Guid? value = null;
        var cut = Render<CustomerSelector>(parameters => parameters
            .Add(selector => selector.Customers, customers)
            .Add(selector => selector.Value, value)
            .Add(selector => selector.ValueExpression, () => value));
        await cut.Find("input.form-control").FocusAsync();
        var openMenus = cut.FindAll(".dropdown-menu").Count;

        // Act
        await cut.Find("input.form-control").BlurAsync();

        // Assert
        openMenus.ShouldBe(1);
        cut.FindAll(".dropdown-menu").ShouldBeEmpty();
    }

    [Fact]
    public void A_stored_customer_missing_from_the_choices_shows_no_selection_badge()
    {
        // Arrange
        var customers = new List<GetCustomerDto> { BuildCustomerDto() };
        Guid? value = Guid.NewGuid();

        // Act
        var cut = Render<CustomerSelector>(parameters => parameters
            .Add(selector => selector.Customers, customers)
            .Add(selector => selector.Value, value)
            .Add(selector => selector.ValueExpression, () => value));

        // Assert
        cut.FindAll(".badge.bg-primary").ShouldBeEmpty();
    }

    [Fact]
    public async Task An_open_search_without_text_shows_no_empty_result_notice()
    {
        // Arrange
        Guid? value = null;
        var cut = Render<CustomerSelector>(parameters => parameters
            .Add(selector => selector.Customers, [])
            .Add(selector => selector.Value, value)
            .Add(selector => selector.ValueExpression, () => value));

        // Act
        await cut.Find("input.form-control").FocusAsync();

        // Assert
        cut.FindAll(".dropdown-menu").ShouldBeEmpty();
        cut.Markup.ShouldNotContain("No customers found", StringComparison.Ordinal);
    }
}
