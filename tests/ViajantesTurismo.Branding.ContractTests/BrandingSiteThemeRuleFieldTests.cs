using SharedKernel.Branding;
using ViajantesTurismo.Branding.ContractTests.Infrastructure;
using ViajantesTurismo.Branding.Contracts.Http;

namespace ViajantesTurismo.Branding.ContractTests;

/// <summary>Verifies that every broken theme rule is reported on the Branding setting an administrator can change to fix it.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class BrandingSiteThemeRuleFieldTests
{
    [Theory]
    [InlineData("#000000", "#000000", "#000000", "#000000", nameof(BrandingSettingsDto.PrimaryColor))]
    [InlineData("#000000", "#000000", "#000000", "#000000", nameof(BrandingSettingsDto.TextColor))]
    [InlineData("#000000", "#000000", "#000000", "#000000", nameof(BrandingSettingsDto.BackgroundColor))]
    [InlineData("#000000", "#000000", "#F97316", "#000000", nameof(BrandingSettingsDto.BackgroundColor))]
    [InlineData("#000000", "#000000", "#BBBBBB", "#000000", nameof(BrandingSettingsDto.BackgroundColor))]
    [InlineData("#000000", "#FFFFFF", "#FFFFFF", "#000000", nameof(BrandingSettingsDto.AccentColor))]
    [InlineData("#000000", "#000000", "#000000", "#FFFFFF", nameof(BrandingSettingsDto.PrimaryColor))]
    [InlineData("#6B7280", "#000000", "#FFFFFF", "#000000", nameof(BrandingSettingsDto.PrimaryColor))]
    [InlineData("#000000", "#000000", "#FFFFFF", "#6B7280", nameof(BrandingSettingsDto.TextColor))]
    public void A_broken_rule_is_reported_on_a_setting_and_never_on_an_internal_theme_path(
        string primary, string accent, string background, string text, string expectedField)
    {
        // Arrange
        var settings = BrandingSiteThemeTestData.CreateSettings();
        settings.PrimaryColor = primary;
        settings.AccentColor = accent;
        settings.BackgroundColor = background;
        settings.TextColor = text;
        string[] settingFields =
        [
            nameof(BrandingSettingsDto.PrimaryColor), nameof(BrandingSettingsDto.AccentColor),
            nameof(BrandingSettingsDto.BackgroundColor), nameof(BrandingSettingsDto.TextColor)
        ];

        // Act
        var result = BrandingSiteTheme.Create(settings);

        // Assert
        result.IsFailure.ShouldBeTrue();
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors.Keys.ShouldContain(expectedField);
        errors.Keys.Except(settingFields).ShouldBeEmpty();
        errors[expectedField].ShouldNotBeEmpty();
    }
}
