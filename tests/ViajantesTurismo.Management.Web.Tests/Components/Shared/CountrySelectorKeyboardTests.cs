using Microsoft.AspNetCore.Components.Web;
using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class CountrySelectorKeyboardTests : BunitContext
{
    private const string FocusIdentifier = "Blazor._internal.domWrapper.focus";

    public CountrySelectorKeyboardTests()
    {
        JSInterop.SetupVoid(FocusIdentifier, _ => true).SetVoidResult();
    }

    [Theory]
    [InlineData("Escape", true, 0, 1)]
    [InlineData("Enter", true, 1, 0)]
    [InlineData("Escape", false, 0, 0)]
    public async Task Only_escape_closes_an_open_list_and_returns_focus(string key, bool open, int expectedMenus, int expectedFocusCalls)
    {
        // Arrange
        var countries = new List<CountryInfo> { new() { Code = "PT", Name = "Portugal" } };
        var value = string.Empty;
        var cut = Render<CountrySelector>(parameters => parameters
            .Add(selector => selector.Countries, countries)
            .Add(selector => selector.Value, value)
            .Add(selector => selector.ValueExpression, () => value));
        if (open)
        {
            await cut.Find("button.form-select").ClickAsync();
        }

        // Act
        await cut.Find("div.position-relative").KeyDownAsync(new KeyboardEventArgs { Key = key });

        // Assert
        cut.FindAll(".country-dropdown-menu").Count.ShouldBe(expectedMenus);
        JSInterop.Invocations.Count(invocation => invocation.Identifier == FocusIdentifier).ShouldBe(expectedFocusCalls);
    }
}
