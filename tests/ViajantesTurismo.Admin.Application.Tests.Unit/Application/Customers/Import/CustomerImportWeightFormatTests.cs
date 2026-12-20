using System.Globalization;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Application.Import;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

/// <summary>Protects the weight a customer file states, whichever decimal separator it uses and wherever the import runs.</summary>
public sealed class CustomerImportWeightFormatTests
{
    private static readonly DateOnly Today = new(2030, 1, 1);

    /// <summary>Gets a server culture, a weight as written in the file, and the weight it means.</summary>
    public static TheoryData<string, string, decimal> Weights => new()
    {
        { "", "49,5", 49.5m },
        { "", "49.5", 49.5m },
        { "en-US", "70,5", 70.5m },
        { "pt-BR", "75.5", 75.5m },
        { "pt-BR", "75,5", 75.5m },
        { "pt-BR", "80", 80m }
    };

    [Theory]
    [MemberData(nameof(Weights))]
    public void A_decimal_point_or_comma_means_the_same_weight_in_every_server_culture(string culture, string text, decimal expected)
    {
        // Arrange
        var (document, row) = MappingInputs.Create(overrides: new Dictionary<string, string> { ["WeightKg"] = text });
        using var scope = new CultureScope(CultureInfo.GetCultureInfo(culture));

        // Act
        var result = RowToCustomerMapper.MapCustomer(document, row, Today);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.PhysicalInfo.WeightKg.ShouldBe(expected);
    }

    [Theory]
    [InlineData("1.049,5")]
    [InlineData("1,049.5")]
    [InlineData("4,9,5")]
    public void A_weight_with_more_than_one_separator_is_refused(string text)
    {
        // Arrange
        var (document, row) = MappingInputs.Create(overrides: new Dictionary<string, string> { ["WeightKg"] = text });

        // Act
        var result = RowToCustomerMapper.MapCustomer(document, row, Today);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("WeightKg has invalid format.");
    }

    [Theory]
    [InlineData(" 75 ", 75)]
    [InlineData("+75", 75)]
    public void A_weight_with_surrounding_spaces_or_a_plus_sign_is_read(string text, decimal expected)
    {
        // Arrange
        var (document, row) = MappingInputs.Create();
        var padded = CsvRow.Create(document.Headers.Select((header, index) => header == "WeightKg" ? text : row[index]));

        // Act
        var result = RowToCustomerMapper.MapCustomer(document, padded, Today);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.PhysicalInfo.WeightKg.ShouldBe(expected);
    }

    [Fact]
    public void A_negative_weight_is_read_as_a_number_and_refused_for_its_value()
    {
        // Arrange
        var (document, row) = MappingInputs.Create(overrides: new Dictionary<string, string> { ["WeightKg"] = "-75" });

        // Act
        var result = RowToCustomerMapper.MapCustomer(document, row, Today);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldNotContain("invalid format", StringComparison.Ordinal);
    }
}
