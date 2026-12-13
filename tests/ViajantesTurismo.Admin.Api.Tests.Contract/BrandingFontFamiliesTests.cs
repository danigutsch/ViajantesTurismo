using SharedKernel.Testing;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

[TestScope(TestScope.Component)]
public sealed class BrandingFontFamiliesTests
{
    [Fact]
    public void The_supported_font_families_are_a_fixed_list_that_callers_cannot_change()
    {
        // Arrange
        var families = BrandingFontFamilies.All;

        // Act
        var changeable = families is IList<string> { IsReadOnly: false };

        // Assert
        families.ShouldBe(["Arial", "Georgia", "Inter", "system-ui", "Verdana"]);
        changeable.ShouldBeFalse();
    }

    [Theory]
    [InlineData(BrandingFontFamilies.DefaultHeading)]
    [InlineData(BrandingFontFamilies.DefaultBody)]
    public void Each_default_font_family_is_a_supported_family(string defaultFamily)
    {
        // Arrange
        var families = BrandingFontFamilies.All;

        // Act
        var supported = families.Contains(defaultFamily, StringComparer.Ordinal);

        // Assert
        supported.ShouldBeTrue();
    }
}
