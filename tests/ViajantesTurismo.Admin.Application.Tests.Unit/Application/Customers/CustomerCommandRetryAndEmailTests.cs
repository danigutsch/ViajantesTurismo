using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Customers.CreateCustomer;
using ViajantesTurismo.Admin.Application.Customers.UpdateCustomer;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers;

public sealed class CustomerCommandRetryAndEmailTests
{
    [Fact]
    public async Task A_repeated_create_is_an_already_created_conflict_before_the_email_check()
    {
        // Arrange
        var dto = DtoBuilders.BuildCreateCustomerDto(email: "retry.traveler@example.com");
        var command = new CreateCustomerCommand(
            Guid.CreateVersion7(),
            dto.PersonalInfo,
            dto.IdentificationInfo,
            dto.ContactInfo,
            dto.Address,
            dto.PhysicalInfo,
            dto.AccommodationPreferences,
            dto.EmergencyContact,
            dto.MedicalInfo);
        var store = new FakeCustomerStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateCustomerCommandHandler(store, unitOfWork, TimeProvider.System);
        var first = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Act
        var retried = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        retried.ErrorDetails.ShouldBe(CreationErrors.AlreadyCreated().ErrorDetails);
        store.AllCustomers.ShouldHaveSingleItem().Id.ShouldBe(command.CustomerId);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Update_with_an_unusable_email_is_rejected_and_keeps_the_stored_email(bool loneSurrogate)
    {
        // Arrange
        var email = loneSurrogate ? string.Concat("traveler", '\uD800', "@example.com") : "   ";
        var existing = EntityBuilders.BuildCustomer(new CustomerOptions(Email: "original@example.com"));
        var store = new FakeCustomerStore();
        store.Seed(existing);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateCustomerCommandHandler(store, unitOfWork, TimeProvider.System);
        var dto = DtoBuilders.BuildUpdateCustomerDto(email: "placeholder@example.com");
        var command = new UpdateCustomerCommand(
            existing.Id,
            static _ => true,
            dto.PersonalInfo,
            dto.IdentificationInfo,
            dto.ContactInfo with
            {
                Email = email
            },
            dto.Address,
            dto.PhysicalInfo,
            dto.AccommodationPreferences,
            dto.EmergencyContact,
            dto.MedicalInfo);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        existing.ContactInfo.Email.Value.ShouldBe("original@example.com");
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
