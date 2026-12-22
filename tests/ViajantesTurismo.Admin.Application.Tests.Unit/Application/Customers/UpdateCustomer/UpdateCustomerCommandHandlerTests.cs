using ViajantesTurismo.Admin.Application.Customers.UpdateCustomer;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.UpdateCustomer;

public sealed class UpdateCustomerCommandHandlerTests
{
    private readonly FakeCustomerStore _store;
    private readonly UpdateCustomerCommandHandler _sut;

    public UpdateCustomerCommandHandlerTests()
    {
        _store = new FakeCustomerStore();
        _sut = new UpdateCustomerCommandHandler(_store, new FakeUnitOfWork(), TimeProvider.System);
    }

    [Fact]
    public async Task Handle_succeeds_for_valid_update()
    {
        // Arrange
        var existing = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "original@example.com"));
        _store.Seed(existing);

        var command = CustomerCommands.Update(existing.Id, DtoBuilders.BuildUpdateCustomerDto(lastName: "Smith", email: "updated@example.com"));

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue("Expected successful update.");
        var updated = await _store.GetById(existing.Id, CancellationToken.None);
        _ = updated.ShouldNotBeNull();
        updated.PersonalInfo.LastName.ShouldBe("Smith");
        updated.ContactInfo.Email.Value.ShouldBe("updated@example.com");
    }

    [Fact]
    public async Task Handle_returns_notfound_for_missing_customer()
    {
        // Arrange
        var command = CustomerCommands.Update(Guid.NewGuid(), DtoBuilders.BuildUpdateCustomerDto(email: "nonexistent@example.com"));

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task Handle_returns_invalid_for_duplicate_email()
    {
        // Arrange
        var existing1 = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "a@example.com"));
        var existing2 = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "dup@example.com"));
        _store.Seed(existing1);
        _store.Seed(existing2);

        var command = CustomerCommands.Update(existing1.Id, DtoBuilders.BuildUpdateCustomerDto(email: "dup@example.com"));

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task Handle_returns_invalid_without_changing_the_customer_when_address_is_invalid()
    {
        // Arrange
        var existing = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "address@example.com"));
        _store.Seed(existing);
        var originalStreet = existing.Address.Street;
        var valid = CustomerCommands.Update(existing.Id, DtoBuilders.BuildUpdateCustomerDto(email: "address@example.com"));
        var command = valid with
        {
            Address = valid.Address with
            {
                Street = ""
            },
            MedicalInfo = valid.MedicalInfo with
            {
                Allergies = new string('A', 501)
            }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        existing.Address.Street.ShouldBe(originalStreet);
    }
}
