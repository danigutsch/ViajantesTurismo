using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

public sealed class CustomerImportUnreadableInputTests
{
    [Theory]
    [InlineData("BirthDate")]
    [InlineData("HeightCentimeters")]
    [InlineData("BikeType")]
    [InlineData("BedType")]
    public void MapCustomer_reports_a_missing_header_whose_value_would_otherwise_be_parsed(string header)
    {
        // Arrange
        var headers = MappingInputs.CompleteHeaders.Where(candidate => candidate != header).ToArray();
        var (document, row) = MappingInputs.Create(headers: headers);

        // Act
        var result = RowToCustomerMapper.MapCustomer(document, row, new DateOnly(2030, 1, 1));

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var validationErrors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        validationErrors["headers"].ShouldContain($"Required header '{header}' is missing.");
        validationErrors.Keys.ShouldNotContain(header);
    }

    [Fact]
    public async Task The_command_handler_fails_with_the_CSV_error_when_the_text_cannot_be_parsed()
    {
        // Arrange
        var store = new FakeCustomerStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CustomerImportCommandHandler(store, unitOfWork, TimeProvider.System);
        var command = new CustomerImportCommand(string.Empty, DryRun: false);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.AllCustomers.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
