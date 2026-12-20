using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

/// <summary>Protects the decision to keep the existing customer when the conflict is inside the imported file.</summary>
public sealed class CustomerImportKeepDecisionTests
{
    private const string FirstEmail = "joao.silva@example.com";
    private const string SameNameEmail = "joao.silva.2@example.com";

    [Fact]
    public async Task Keeping_the_first_of_two_people_with_one_name_does_not_create_the_second()
    {
        // Arrange
        var scenario = new CustomerImportWorkflowScenario();
        var csv = CustomerImportWorkflowScenario.Csv(
            CustomerImportWorkflowCsvRows.Build("João", "Silva", FirstEmail),
            CustomerImportWorkflowCsvRows.Build("Joao", "Silva", SameNameEmail));

        // Act
        var result = await scenario.Service.Commit(
            csv, new Dictionary<string, string> { [SameNameEmail] = "keep" }, TestContext.Current.CancellationToken);

        // Assert
        result.SuccessCount.ShouldBe(1);
        result.ErrorCount.ShouldBe(0);
        result.SuccessRows.ShouldNotBeNull().ShouldHaveSingleItem().Email.ShouldBe(FirstEmail);
        scenario.Store.AllCustomers.ShouldHaveSingleItem().ContactInfo.Email.Value.ShouldBe(FirstEmail);
    }

    [Fact]
    public async Task Overwriting_a_conflict_about_a_shared_name_creates_the_second_person()
    {
        // Arrange
        var scenario = new CustomerImportWorkflowScenario();
        var csv = CustomerImportWorkflowScenario.Csv(
            CustomerImportWorkflowCsvRows.Build("João", "Silva", FirstEmail),
            CustomerImportWorkflowCsvRows.Build("Joao", "Silva", SameNameEmail));

        // Act
        var result = await scenario.Service.Commit(
            csv, new Dictionary<string, string> { [SameNameEmail] = "overwrite" }, TestContext.Current.CancellationToken);

        // Assert
        result.SuccessCount.ShouldBe(2);
        scenario.Store.AllCustomers.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Keeping_a_new_email_that_the_file_repeats_still_creates_its_first_row()
    {
        // Arrange
        var scenario = new CustomerImportWorkflowScenario();
        var csv = CustomerImportWorkflowScenario.Csv(
            CustomerImportWorkflowCsvRows.Build("Ana", "Souza", FirstEmail),
            CustomerImportWorkflowCsvRows.Build("Bia", "Costa", FirstEmail.ToUpperInvariant()));

        // Act
        var result = await scenario.Service.Commit(
            csv, new Dictionary<string, string> { [FirstEmail] = "keep" }, TestContext.Current.CancellationToken);

        // Assert
        result.SuccessCount.ShouldBe(1);
        result.ErrorCount.ShouldBe(1);
        scenario.Store.AllCustomers.ShouldHaveSingleItem().PersonalInfo.FirstName.ShouldBe("Ana");
    }

    [Fact]
    public async Task A_row_left_out_by_a_keep_decision_is_not_reported_for_retry_when_saving_hits_a_duplicate_email()
    {
        // Arrange
        var store = new FakeCustomerStore();
        var handler = new CustomerImportCommandHandler(store, new RolledBackCustomerEmailConflictUnitOfWork(store), TimeProvider.System);
        var service = new CustomerImportWorkflowService(
            store, new CustomerImportConflictDetector(store), new CustomerImportTestSender(CustomerImportPipeline.Around(handler)), TimeProvider.System);
        var csv = CustomerImportWorkflowScenario.Csv(
            CustomerImportWorkflowCsvRows.Build("Ana", "Souza", FirstEmail),
            CustomerImportWorkflowCsvRows.Build("Bia", "Costa", SameNameEmail));

        // Act
        var result = await service.Commit(
            csv, new Dictionary<string, string> { [SameNameEmail] = "keep" }, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorRows.ShouldNotBeNull().ShouldHaveSingleItem().Email.ShouldBe(FirstEmail);
    }
}
