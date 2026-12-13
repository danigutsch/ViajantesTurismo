using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class CountrySelectorDescriptionTests : BunitContext
{
    [Theory]
    [InlineData("", null, null)]
    [InlineData("", "nationality-error", "nationality-error")]
    [InlineData("Portugal", null, "nationality-selection")]
    [InlineData("Portugal", "nationality-error", "nationality-selection nationality-error")]
    public void The_button_is_described_by_the_selection_and_the_messages_of_its_field(string value, string? messageId, string? expected)
    {
        // Arrange
        var countries = new List<CountryInfo> { new() { Code = "PT", Name = "Portugal" } };

        // Act
        var cut = Render<CountrySelector>(parameters =>
        {
            parameters.Add(selector => selector.Id, "nationality")
                .Add(selector => selector.Countries, countries)
                .Add(selector => selector.Value, value)
                .Add(selector => selector.ValueExpression, () => value);
            if (messageId is not null)
            {
                parameters.AddUnmatched("aria-describedby", messageId);
            }
        });

        // Assert
        cut.Find("button#nationality").GetAttribute("aria-describedby").ShouldBe(expected);
    }
}
