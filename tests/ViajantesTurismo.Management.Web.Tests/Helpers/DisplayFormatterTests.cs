using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Helpers;

namespace ViajantesTurismo.Management.Web.Tests.Helpers;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Unit)]
public sealed class DisplayFormatterTests
{
    [Fact]
    public void A_date_and_time_is_shown_as_day_month_year()
    {
        // Arrange
        DateTime? value = new DateTime(2031, 2, 3, 14, 5, 0, DateTimeKind.Utc);

        // Act
        var date = DateFormatter.FormatDate(value);
        var dateTime = DateFormatter.FormatDateTime(value.Value);

        // Assert
        date.ShouldBe("03/02/2031");
        dateTime.ShouldBe("03/02/2031 14:05");
    }

    [Fact]
    public void A_missing_date_has_no_text()
    {
        // Arrange
        DateTime? missingDateTime = null;
        DateOnly? missingDate = null;

        // Act
        var dateTimeText = DateFormatter.FormatDate(missingDateTime);
        var dateText = DateFormatter.FormatDate(missingDate);

        // Assert
        dateTimeText.ShouldBeNull();
        dateText.ShouldBeNull();
    }

    [Theory]
    [InlineData(BikeTypeDto.None, "None")]
    [InlineData(BikeTypeDto.Regular, "Regular Bike")]
    [InlineData(BikeTypeDto.EBike, "E-Bike")]
    [InlineData((BikeTypeDto)99, "99")]
    public void A_bike_type_is_shown_by_its_customer_facing_name(BikeTypeDto bikeType, string expected)
    {
        // Arrange
        // Act
        var text = EnumFormatter.Format(bikeType);

        // Assert
        text.ShouldBe(expected);
    }

    [Theory]
    [InlineData("BR", "Brazil")]
    [InlineData("Atlantis", "Atlantis")]
    [InlineData(null, "")]
    public void A_country_is_shown_by_name_or_falls_back_to_the_stored_text(string? code, string expected)
    {
        // Arrange
        // Act
        var text = CountryFormatter.FormatCountry(code);

        // Assert
        text.ShouldBe(expected);
    }
}
