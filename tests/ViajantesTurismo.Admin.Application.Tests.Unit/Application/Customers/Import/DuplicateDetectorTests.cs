using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Application.Import;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

public class DuplicateDetectorTests
{
    [Fact]
    public void FindDuplicateEmailLineNumbers_with_duplicate_email_flags_second_row()
    {
        // Arrange
        var headers = new[] { "FirstName", "LastName", "Email" };
        var rows = new[]
        {
            CsvRow.Create(["John", "Doe", "john.doe@example.com"]),
            CsvRow.Create(["Jane", "Doe", "JOHN.DOE@example.com"])
        };

        var documentResult = CsvDocument.Create(headers, rows);
        var document = documentResult.Value;

        // Act
        var duplicateLineNumbers = DuplicateDetector.FindDuplicateEmailLineNumbers(document);

        // Assert
        var duplicateLineNumber = duplicateLineNumbers.ShouldHaveSingleItem();
        duplicateLineNumber.ShouldBe(3);
    }

    [Fact]
    public void FindDuplicateNameLineNumbers_with_diacritics_variation_flags_second_row()
    {
        // Arrange
        var headers = new[] { "FirstName", "LastName", "Email" };
        var rows = new[]
        {
            CsvRow.Create(["José", "Silva", "jose.silva@example.com"]),
            CsvRow.Create(["Jose", "Silva", "jose2.silva@example.com"])
        };

        var documentResult = CsvDocument.Create(headers, rows);
        var document = documentResult.Value;

        // Act
        var duplicateLineNumbers = DuplicateDetector.FindDuplicateNameLineNumbers(document);

        // Assert
        var duplicateLineNumber = duplicateLineNumbers.ShouldHaveSingleItem();
        duplicateLineNumber.ShouldBe(3);
    }

    [Fact]
    public async Task FindDatabaseEmailConflicts_with_matching_email_returns_conflict()
    {
        // Arrange
        const string csv = "FirstName,LastName,Email\nJohn,Doe,john.doe@example.com";
        var store = new FakeCustomerStore(["JOHN.DOE@EXAMPLE.COM"]);
        var detector = new CustomerImportConflictDetector(store);

        // Act
        var conflicts = await detector.FindDatabaseEmailConflicts(csv, CancellationToken.None);

        // Assert
        var conflict = conflicts.ShouldHaveSingleItem();
        conflict.ShouldBe(new ImportConflictDto("john.doe@example.com"));
    }

    [Fact]
    public void FindDuplicateEmailLineNumbers_ignores_rows_without_an_email()
    {
        // Arrange
        var documentResult = CsvDocument.Parse("FirstName,LastName,Email\nJohn,Doe,\nJane,Roe,\nAna,Lima,ana@example.com");
        documentResult.IsSuccess.ShouldBeTrue();

        // Act
        var duplicateLineNumbers = DuplicateDetector.FindDuplicateEmailLineNumbers(documentResult.Value);

        // Assert
        duplicateLineNumbers.ShouldBeEmpty();
    }
}
