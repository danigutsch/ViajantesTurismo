using ViajantesTurismo.Admin.Application.Customers.Import;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

public sealed class CustomerImportCommandHandlerResolutionTests
{
    private const string Email = "existing@example.com";

    [Fact]
    public async Task Handle_counts_a_row_for_an_existing_email_as_an_error_when_no_resolutions_are_given()
    {
        // Arrange
        var scenario = await CustomerImportHandlerScenario.WithImported("Ana", "Silva", Email);
        var again = CustomerImportWorkflowScenario.CsvFor("Beatriz", "Silva", Email);

        // Act
        var response = await scenario.Handler.Handle(new CustomerImportCommand(again, false), TestContext.Current.CancellationToken);

        // Assert
        var result = response.ShouldBeSuccess();
        result.ShouldHaveCounts(0, 1);
        scenario.Store.AllCustomers.ShouldHaveSingleItem().PersonalInfo.FirstName.ShouldBe("Ana");
    }

    [Fact]
    public async Task Handle_counts_an_overwrite_as_an_error_when_the_existing_customer_cannot_be_loaded()
    {
        // Arrange
        var scenario = CustomerImportHandlerScenario.WithSeededEmail(Email);
        var csv = CustomerImportWorkflowScenario.CsvFor("Ana", "Silva", Email);

        // Act
        var response = await scenario.Handler.Handle(
            new CustomerImportCommand(csv, false)
            {
                ConflictResolutions = new Dictionary<string, string> { [Email] = "overwrite" },
            },
            TestContext.Current.CancellationToken);

        // Assert
        var result = response.ShouldBeSuccess();
        result.ShouldHaveCounts(0, 1);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_stops_before_the_next_row_when_the_token_is_cancelled_while_reading_a_row()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        CancellingCustomerStore store = null!;
        var scenario = CustomerImportHandlerScenario.Reading(inner => store = new CancellingCustomerStore(inner, cancellation, cancelOnAdd: false));
        var csv = CustomerImportWorkflowScenario.Csv(
            CustomerImportWorkflowCsvRows.Build("Ana", "Silva", "ana@example.com"),
            CustomerImportWorkflowCsvRows.Build("Bia", "Souza", "bia@example.com"));
        Func<Task> handle = async () => await scenario.Handler.Handle(new CustomerImportCommand(csv, false), cancellation.Token);

        // Act
        await handle.ShouldThrow<OperationCanceledException>();

        // Assert
        scenario.Store.AllCustomers.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        store.EmailExistsCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_adds_no_customer_when_the_token_is_cancelled_after_the_last_row_was_read()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var scenario = CustomerImportHandlerScenario.Reading(inner => new CancellingCustomerStore(inner, cancellation, cancelOnAdd: false));
        var csv = CustomerImportWorkflowScenario.CsvFor("Ana", "Silva", "ana@example.com");
        Func<Task> handle = async () => await scenario.Handler.Handle(new CustomerImportCommand(csv, false), cancellation.Token);

        // Act
        await handle.ShouldThrow<OperationCanceledException>();

        // Assert
        scenario.Store.AllCustomers.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_does_not_save_when_the_token_is_cancelled_while_customers_are_added()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var scenario = CustomerImportHandlerScenario.Reading(inner => new CancellingCustomerStore(inner, cancellation, cancelOnAdd: true));
        var csv = CustomerImportWorkflowScenario.CsvFor("Ana", "Silva", "ana@example.com");
        Func<Task> handle = async () => await scenario.Handler.Handle(new CustomerImportCommand(csv, false), cancellation.Token);

        // Act
        await handle.ShouldThrow<OperationCanceledException>();

        // Assert
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
