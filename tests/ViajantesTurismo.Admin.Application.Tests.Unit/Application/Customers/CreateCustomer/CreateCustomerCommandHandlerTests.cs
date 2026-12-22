using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Customers.CreateCustomer;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.CreateCustomer;

public sealed class CreateCustomerCommandHandlerTests
{
    [Fact]
    public async Task Handle_returns_invalid_for_an_email_with_a_lone_surrogate()
    {
        // Arrange
        var dto = DtoBuilders.BuildCreateCustomerDto(email: "traveler\uD800@example.com");
        var command = CustomerCommands.Create(dto);
        var store = new FakeCustomerStore();
        var handler = new CreateCustomerCommandHandler(store, new FakeUnitOfWork(), TimeProvider.System);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.AllCustomers.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_returns_invalid_without_creating_a_customer_when_address_or_physical_info_is_invalid()
    {
        // Arrange
        var dto = DtoBuilders.BuildCreateCustomerDto(email: "invalid-details@example.com");
        var command = CustomerCommands.Create(dto with
        {
            Address = dto.Address with
            {
                Street = ""
            },
            PhysicalInfo = dto.PhysicalInfo with
            {
                WeightKg = 0m
            },
            EmergencyContact = dto.EmergencyContact with
            {
                Name = ""
            }
        });
        var store = new FakeCustomerStore();
        var handler = new CreateCustomerCommandHandler(store, new FakeUnitOfWork(), TimeProvider.System);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.AllCustomers.ShouldBeEmpty();
    }
}
