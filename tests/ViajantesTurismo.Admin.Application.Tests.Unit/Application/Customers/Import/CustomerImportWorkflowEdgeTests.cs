using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Application.Import;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

public sealed class CustomerImportWorkflowEdgeTests
{
    [Theory]
    [InlineData(true, "Import")]
    [InlineData(false, "Csv")]
    [TestFocus(TestFocus.Regression)]
    public async Task Import_adds_the_dispatched_failure_to_the_row_errors(bool hasValidationField, string expectedField)
    {
        // Arrange
        const string detail = "The import could not be committed.";
        var failure = hasValidationField
            ? Result.Invalid<ImportResult>("Import validation failed.", "Import", detail)
            : Result.Conflict<ImportResult>(detail);
        var scenario = CustomerImportWorkflowScenario.DispatchingFailure(failure);
        var csv = CustomerImportWorkflowScenario.Csv(
            CustomerImportWorkflowCsvRows.Build("Ana", "Silva", "ana@example.com"),
            CustomerImportWorkflowCsvRows.Build(string.Empty, "Souza", "bia@example.com"));

        // Act
        var result = await scenario.Service.Import(csv, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldHaveCounts(0, 2);
        result.SuccessRows.ShouldNotBeNull().ShouldBeEmpty();
        var errors = result.ErrorRows.ShouldNotBeNull();
        errors.ShouldHaveCount(2);
        errors[0].LineNumber.ShouldBe(3);
        errors[1].LineNumber.ShouldBe(1);
        errors[1].Field.ShouldBe(expectedField);
        errors[1].Message.ShouldBe(detail);
        scenario.Store.AllCustomers.ShouldBeEmpty();
    }

    [Fact]
    public async Task Commit_reports_a_retry_error_when_persistence_rejects_an_import_without_success_candidates()
    {
        // Arrange
        var scenario = CustomerImportWorkflowScenario.WithConcurrentInsertOf(
            "other@example.com", inner => new ScriptedCustomerStore(inner, call => call == 1));
        var csv = CustomerImportWorkflowScenario.CsvFor("Ana", "Silva", "ana@example.com");

        // Act
        var result = await scenario.Service.Commit(csv, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldHaveCounts(0, 1);
        var error = result.ErrorRows.ShouldNotBeNull().ShouldHaveSingleItem();
        error.LineNumber.ShouldBe(1);
        error.Field.ShouldBe("Email");
        error.Message.ShouldBe("Persistence rejected a duplicate Customer email. Retry the import.");
    }

    [Fact]
    public async Task Import_requires_a_resolution_when_the_email_appears_in_the_database_after_conflict_detection()
    {
        // Arrange
        var scenario = CustomerImportWorkflowScenario.Reading(inner => new ScriptedCustomerStore(inner, call => call == 2 ? true : null));
        var csv = CustomerImportWorkflowScenario.CsvFor("Ana", "Silva", "ana@example.com");

        // Act
        var result = await scenario.Service.Import(csv, TestContext.Current.CancellationToken);

        // Assert
        var error = result.ErrorRows.ShouldNotBeNull().ShouldHaveSingleItem();
        error.LineNumber.ShouldBe(2);
        error.Message.ShouldBe("Conflict requires resolution.");
        error.Email.ShouldBe("ana@example.com");
    }

    [Fact]
    public async Task Commit_leaves_out_success_rows_for_customers_the_store_no_longer_returns()
    {
        // Arrange
        var scenario = CustomerImportWorkflowScenario.Reading(inner => new ScriptedCustomerStore(inner, hideCustomers: true));
        var csv = CustomerImportWorkflowScenario.CsvFor("Ana", "Silva", "ana@example.com");

        // Act
        var result = await scenario.Service.Commit(csv, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        // Assert
        result.SuccessCount.ShouldBe(1);
        result.SuccessRows.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task Conflict_detection_does_not_look_up_rows_without_an_email()
    {
        // Arrange
        var store = new ScriptedCustomerStore(new FakeCustomerStore());
        var detector = new CustomerImportConflictDetector(store);
        var csv = CustomerImportWorkflowScenario.Csv(
            CustomerImportWorkflowCsvRows.Build("Ana", "Silva", string.Empty),
            CustomerImportWorkflowCsvRows.Build("Ana", "Silva", "   "));

        // Act
        var conflicts = await detector.FindDatabaseEmailConflicts(csv, TestContext.Current.CancellationToken);

        // Assert
        conflicts.ShouldBeEmpty();
        store.EmailExistsCalls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Import_reports_the_message_of_the_first_invalid_field()
    {
        // Arrange
        var scenario = new CustomerImportWorkflowScenario();
        var csv = CustomerImportWorkflowScenario.CsvFor(string.Empty, string.Empty, "ana@example.com");

        // Act
        var result = await scenario.Service.Import(csv, TestContext.Current.CancellationToken);

        // Assert
        var error = result.ErrorRows.ShouldNotBeNull().ShouldHaveSingleItem();
        error.Field.ShouldNotBeNull();
        error.Message.ShouldNotBe("Multiple validation errors occurred.");
    }
}
