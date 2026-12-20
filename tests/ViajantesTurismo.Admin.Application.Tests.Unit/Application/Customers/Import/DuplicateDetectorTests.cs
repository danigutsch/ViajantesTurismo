using DuplicateRow = SharedKernel.Tabular.DuplicateRow;
using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Application.Import;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

public class DuplicateDetectorTests
{
    [Fact]
    public void FindDuplicateEmailRows_with_duplicate_email_flags_second_row()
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
        var duplicates = DuplicateDetector.FindDuplicateEmailRows(document);

        // Assert
        duplicates.ShouldHaveSingleItem().ShouldBe(new DuplicateRow(3, 1));
    }

    [Fact]
    public void FindDuplicateNameRows_with_diacritics_variation_flags_second_row()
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
        var duplicates = DuplicateDetector.FindDuplicateNameRows(document);

        // Assert
        duplicates.ShouldHaveSingleItem().ShouldBe(new DuplicateRow(3, 1));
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
    public void FindDuplicateEmailRows_ignores_rows_without_an_email()
    {
        // Arrange
        var documentResult = CsvDocument.Parse("FirstName,LastName,Email\nJohn,Doe,\nJane,Roe,\nAna,Lima,ana@example.com");
        documentResult.IsSuccess.ShouldBeTrue();

        // Act
        var duplicates = DuplicateDetector.FindDuplicateEmailRows(documentResult.Value);

        // Assert
        duplicates.ShouldBeEmpty();
    }

    [Fact]
    public void FindDuplicateEmailRows_names_the_physical_line_and_the_row_index_after_a_multiline_field()
    {
        // Arrange
        var documentResult = CsvDocument.Parse("FirstName,LastName,Email\n\"Jo\nhn\",Doe,john@example.com\nJane,Doe,JOHN@example.com");
        documentResult.IsSuccess.ShouldBeTrue();

        // Act
        var duplicates = DuplicateDetector.FindDuplicateEmailRows(documentResult.Value);

        // Assert
        duplicates.ShouldHaveSingleItem().ShouldBe(new DuplicateRow(4, 1));
    }

    [Fact]
    public void FindDuplicateNameRows_leaves_out_names_that_are_not_well_formed_text()
    {
        // Arrange
        var malformed = "Jo" + '\uD800';
        var document = CsvDocument.Create(
            ["FirstName", "LastName"],
            [CsvRow.Create([malformed, "Silva"]), CsvRow.Create([malformed, "Silva"])]).Value;

        // Act
        var duplicates = DuplicateDetector.FindDuplicateNameRows(document);

        // Assert
        duplicates.ShouldBeEmpty();
    }
}
