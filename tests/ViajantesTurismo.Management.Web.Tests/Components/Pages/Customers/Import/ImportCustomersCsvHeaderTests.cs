using System.Text;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Import;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Unit)]
public sealed class ImportCustomersCsvHeaderTests
{
    [Fact]
    public void ReadHeaders_reads_the_first_record_alone_when_a_later_row_is_malformed()
    {
        // Arrange
        var bytes = Encoding.UTF8.GetBytes("Email,FirstName\nada@example.com");

        // Act
        var headers = ImportCustomersCsvProcessor.ReadHeaders(bytes);

        // Assert
        headers.ShouldBe(["Email", "FirstName"]);
    }

    [Fact]
    public void ReadHeaders_returns_no_headers_when_the_only_record_is_malformed()
    {
        // Arrange
        var bytes = Encoding.UTF8.GetBytes("\"Email,FirstName");

        // Act
        var headers = ImportCustomersCsvProcessor.ReadHeaders(bytes);

        // Assert
        headers.ShouldBeEmpty();
    }

    [Fact]
    public void BuildPreviewRows_shows_an_empty_value_for_a_field_mapped_to_a_column_the_row_does_not_have()
    {
        // Arrange
        var bytes = Encoding.UTF8.GetBytes("Email,Name\nada@example.com,Ada");
        var mappings = new[]
        {
            new CustomerImportFieldMapping(new CustomerImportField("Email", "Email", true), "Email"),
            new CustomerImportFieldMapping(new CustomerImportField("Nickname", "Nickname", false), "Nick"),
        };

        // Act
        var rows = ImportCustomersCsvProcessor.BuildPreviewRows(bytes, ["Email", "Name", "Nick"], mappings, new Dictionary<string, string?>(), 5);

        // Assert
        var row = rows.ShouldHaveSingleItem();
        row["Email"].ShouldBe("ada@example.com");
        row["Nickname"].ShouldBe(string.Empty);
    }

    [Fact]
    public void Choosing_a_mixed_decision_again_keeps_the_field_sources_already_chosen()
    {
        // Arrange
        CustomerImportField[] fields = [new("FirstName", "First name", false), new("LastName", "Last name", false)];
        var state = new ImportCustomerConflictState(
            "ada@example.com",
            new Dictionary<string, string> { ["FirstName"] = "Ada", ["LastName"] = "Byron" },
            new Dictionary<string, string> { ["FirstName"] = "Augusta" });
        state.SetDecision("mixed", fields);
        var seeded = new Dictionary<string, ImportConflictFieldSource>(state.FieldSelections);
        state.SetFieldSource("FirstName", ImportConflictFieldSource.Incoming);
        state.SetDecision("keep", fields);

        // Act
        state.SetDecision("mixed", fields);

        // Assert
        seeded["FirstName"].ShouldBe(ImportConflictFieldSource.Existing);
        seeded["LastName"].ShouldBe(ImportConflictFieldSource.Incoming);
        state.FieldSelections["FirstName"].ShouldBe(ImportConflictFieldSource.Incoming);
        state.FieldSelections["LastName"].ShouldBe(ImportConflictFieldSource.Incoming);
    }
}
