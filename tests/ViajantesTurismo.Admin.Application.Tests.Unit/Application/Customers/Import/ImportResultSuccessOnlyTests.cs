using ViajantesTurismo.Admin.Application.Import;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

public sealed class ImportResultSuccessOnlyTests
{
    [Fact]
    public void Import_result_built_from_successes_alone_reports_no_errors()
    {
        // Arrange
        const int Imported = 7;

        // Act
        var result = new ImportResult(Imported);

        // Assert
        result.SuccessCount.ShouldBe(7);
        result.ErrorCount.ShouldBe(0);
    }
}
