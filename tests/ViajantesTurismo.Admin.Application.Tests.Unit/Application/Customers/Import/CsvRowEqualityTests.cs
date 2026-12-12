using ViajantesTurismo.Admin.Application.Import;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

public sealed class CsvRowEqualityTests
{
    [Fact]
    public void A_CSV_row_is_found_again_in_a_set_that_holds_it()
    {
        // Arrange
        var row = CsvRow.Create(["a", "b"]);
        var other = CsvRow.Create(["a", "c"]);

        // Act
        var rows = new HashSet<CsvRow> { row };

        // Assert
        rows.Contains(row).ShouldBeTrue();
        rows.Contains(other).ShouldBeFalse();
    }
}
