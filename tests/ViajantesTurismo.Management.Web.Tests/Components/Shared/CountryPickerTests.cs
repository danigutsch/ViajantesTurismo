using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class CountryPickerTests : BunitContext
{
    /// <summary>Completes the browser focus call when the list closes.</summary>
    public CountryPickerTests()
    {
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetVoidResult();
    }

    [Fact]
    public void Shows_the_placeholder_when_no_country_is_chosen()
    {
        // Arrange
        var value = string.Empty;

        // Act
        var cut = Render<CountryPicker>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueExpression, () => value));

        // Assert
        cut.Find("button.form-select").TextContent.ShouldBe("-- Select Country --");
    }

    [Fact]
    public void Shows_the_flag_and_name_of_the_chosen_country()
    {
        // Arrange
        var value = "Portugal";

        // Act
        var cut = Render<CountryPicker>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueExpression, () => value));

        // Assert
        var button = cut.Find("button.form-select");
        button.QuerySelector("span.fi.fi-pt").ShouldNotBeNull();
        button.TextContent.ShouldBe("Portugal");
    }

    [Fact]
    public void A_stored_demonym_shows_its_country()
    {
        // Arrange
        var value = "Brazilian";

        // Act
        var cut = Render<CountryPicker>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueExpression, () => value));

        // Assert
        cut.Find("button.form-select").InnerHtml.ShouldContain("fi-br", StringComparison.Ordinal);
        cut.Find("button.form-select").TextContent.ShouldBe("Brazil");
    }

    [Theory]
    [InlineData("Aland", "ax")]
    [InlineData("Saint Barthelemy", "bl")]
    [InlineData("Bonaire", "bq")]
    [InlineData("Democratic Republic of the Congo", "cd")]
    [InlineData("Republic of the Congo", "cg")]
    [InlineData("Ivory Coast", "ci")]
    [InlineData("Curacao", "cw")]
    [InlineData("Czech Republic", "cz")]
    [InlineData("South Georgia and the South Sandwich Islands", "gs")]
    [InlineData("Hong Kong", "hk")]
    [InlineData("Macao", "mo")]
    [InlineData("Palestine", "ps")]
    [InlineData("Reunion", "re")]
    [InlineData("Saint Helena", "sh")]
    [InlineData("Sao Tome and Principe", "st")]
    [InlineData("French Southern Territories", "tf")]
    [InlineData("East Timor", "tl")]
    [InlineData("Turkey", "tr")]
    [InlineData("U.S. Minor Outlying Islands", "um")]
    public void A_common_country_name_outside_the_list_shows_its_country(string value, string code)
    {
        // Arrange
        // Act
        var cut = Render<CountryPicker>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueExpression, () => value));

        // Assert
        cut.Find("button.form-select").InnerHtml.ShouldContain($"fi-{code}", StringComparison.Ordinal);
    }

    [Fact]
    public void Choosing_a_country_raises_value_changed_with_the_english_name()
    {
        // Arrange
        var value = string.Empty;
        string? chosen = null;
        var cut = Render<CountryPicker>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.ValueExpression, () => value)
            .Add(p => p.ValueChanged, newValue => chosen = newValue));
        cut.Find("button.form-select").Click();
        cut.Find("input[type='text']").Input("Portug");

        // Act
        cut.Find("button.country-selector__item").Click();

        // Assert
        chosen.ShouldBe("Portugal");
    }

    [Fact]
    public void Choosing_a_country_in_code_mode_raises_the_iso_code()
    {
        // Arrange
        var value = string.Empty;
        string? chosen = null;
        var cut = Render<CountryPicker>(parameters => parameters
            .Add(p => p.BindCode, true)
            .Add(p => p.Value, value)
            .Add(p => p.ValueExpression, () => value)
            .Add(p => p.ValueChanged, newValue => chosen = newValue));
        cut.Find("button.form-select").Click();
        cut.Find("input[type='text']").Input("Portug");

        // Act
        cut.Find("button.country-selector__item").Click();

        // Assert
        chosen.ShouldBe("PT");
    }

    [Fact]
    public void Code_mode_shows_the_country_of_a_stored_code_in_any_casing()
    {
        // Arrange
        var value = "es";

        // Act
        var cut = Render<CountryPicker>(parameters => parameters
            .Add(p => p.BindCode, true)
            .Add(p => p.Value, value)
            .Add(p => p.ValueExpression, () => value));

        // Assert
        cut.Find("button.form-select").TextContent.ShouldBe("Spain");
    }

    [Theory]
    [InlineData("", null, null)]
    [InlineData("", "nationality-error", "nationality-error")]
    [InlineData("Portugal", null, "nationality-selection")]
    [InlineData("Portugal", "nationality-error", "nationality-selection nationality-error")]
    public void The_button_is_described_by_the_selection_and_the_messages_of_its_field(string value, string? messageId, string? expected)
    {
        // Arrange
        // Act
        var cut = Render<CountryPicker>(parameters =>
        {
            parameters.Add(picker => picker.Id, "nationality")
                .Add(picker => picker.Value, value)
                .Add(picker => picker.ValueExpression, () => value);
            if (messageId is not null)
            {
                parameters.AddUnmatched("aria-describedby", messageId);
            }
        });

        // Assert
        cut.Find("button#nationality").GetAttribute("aria-describedby").ShouldBe(expected);
    }
}
