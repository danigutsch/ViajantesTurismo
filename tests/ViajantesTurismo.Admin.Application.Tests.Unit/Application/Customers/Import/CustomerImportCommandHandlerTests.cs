using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed class CustomerImportCommandHandlerTests
{
    private readonly FakeUnitOfWork _uow;
    private readonly FakeCustomerStore _fakeCustomerStore;
    private readonly CustomerImportCommandHandler _sut;

    public CustomerImportCommandHandlerTests()
    {
        _uow = new FakeUnitOfWork();
        _fakeCustomerStore = new FakeCustomerStore();
        _sut = new CustomerImportCommandHandler(_fakeCustomerStore, _uow, TimeProvider.System);
    }

    [Theory]
    [InlineData("Regular", "999")]
    [InlineData("DoubleOccupancy", "-1")]
    [InlineData("SingleBed", "2147483647")]
    public async Task Handle_does_not_persist_a_row_with_an_undefined_preference(string validSelection, string undefinedSelection)
    {
        // Arrange
        var csv = CsvRows.Build().Replace(validSelection, undefinedSelection, StringComparison.Ordinal);
        var command = new CustomerImportCommand(csv, DryRun: false);

        // Act
        var response = await _sut.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        var result = response.ShouldBeSuccess();
        result.SuccessCount.ShouldBe(0);
        result.ErrorCount.ShouldBe(1);
        _fakeCustomerStore.AllCustomers.ShouldBeEmpty();
        _uow.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_with_dryrun_true_does_not_persist_changes()
    {
        // Arrange
        var command = new CustomerImportCommand(CsvRows.Build(), DryRun: true);

        // Act
        var response = await _sut.Handle(command, CancellationToken.None);

        // Assert
        var result = response.ShouldBeSuccess();
        result.SuccessCount.ShouldBe(1);
        result.ErrorCount.ShouldBe(0);
        _uow.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_with_dryrun_false_persists_new_customer()
    {
        // Arrange
        var command = new CustomerImportCommand(CsvRows.Build("imported@example.com"), DryRun: false);

        // Act
        var response = await _sut.Handle(command, CancellationToken.None);

        // Assert
        var result = response.ShouldBeSuccess();
        result.SuccessCount.ShouldBe(1);
        result.ErrorCount.ShouldBe(0);
        _uow.SaveEntitiesCallCount.ShouldBe(1);
        var actualValue = await _fakeCustomerStore.EmailExists("imported@example.com", CancellationToken.None);
        actualValue.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_with_duplicate_email_in_file_counts_second_row_as_error()
    {
        // Arrange
        const string duplicateEmail = "dup@example.com";
        const string csv =
            $"{CsvRows.Headers}\n" +
            $"John,Doe,Male,1990-01-01,USA,Engineer,A12345678,USA,{duplicateEmail},+1234567890,123 Main St,Downtown,10001,New York,NY,US,75,175,Regular,DoubleOccupancy,SingleBed,Jane Doe,+0987654321\n" +
            $"Jane,Smith,Female,1992-06-15,USA,Doctor,B87654321,USA,{duplicateEmail},+9876543210,456 Oak Ave,Uptown,20002,Boston,MA,US,65,165,Regular,SingleOccupancy,DoubleBed,Jim Smith,+1122334455";

        var command = new CustomerImportCommand(csv, DryRun: false);

        // Act
        var response = await _sut.Handle(command, CancellationToken.None);

        // Assert
        var result = response.ShouldBeSuccess();
        result.SuccessCount.ShouldBe(1);
        result.ErrorCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_with_email_already_in_database_skips_row_and_counts_as_error()
    {
        // Arrange
        const string existingEmail = "existing@example.com";
        var storeWithExisting = new FakeCustomerStore(seededEmails: [existingEmail]);
        var sut = new CustomerImportCommandHandler(storeWithExisting, _uow, TimeProvider.System);

        var command = new CustomerImportCommand(CsvRows.Build(existingEmail), DryRun: false);

        // Act
        var response = await sut.Handle(command, CancellationToken.None);

        // Assert
        var result = response.ShouldBeSuccess();
        result.SuccessCount.ShouldBe(0);
        result.ErrorCount.ShouldBe(1);
        _uow.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_with_a_canceled_request_does_not_stage_or_commit_customers()
    {
        // Arrange
        var command = new CustomerImportCommand(CsvRows.Build("canceled@example.com"), DryRun: false);
        using var requestCancellation = new CancellationTokenSource();
        await requestCancellation.CancelAsync();

        // Act
        Func<Task> action = async () => await _sut.Handle(command, requestCancellation.Token);

        // Assert
        _ = await action.ShouldThrow<OperationCanceledException>();
        _fakeCustomerStore.AllCustomers.ShouldBeEmpty();
        _uow.SaveEntitiesCallCount.ShouldBe(0);
    }

}
