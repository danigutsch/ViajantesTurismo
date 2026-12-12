using SharedKernel.Mediator;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Customers;
using SharedKernel.Results;
using SharedKernel.InputNormalization;

namespace ViajantesTurismo.Admin.Application.Customers.CreateCustomer;

/// <summary>
/// Handles the creation of a new customer with application-level validation.
/// </summary>
public sealed class CreateCustomerCommandHandler(
    ICustomerStore customerStore,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateCustomerCommand, Result<Guid>>
{
    /// <summary>
    /// Handles the CreateCustomerCommand and returns the ID of the created customer.
    /// </summary>
    /// <param name="command">The command containing customer data.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Result containing the customer ID if successful, or validation errors.</returns>
    public async ValueTask<Result<Guid>> Handle(CreateCustomerCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await customerStore.GetById(command.CustomerId, ct) is not null)
        {
            return CreationErrors.AlreadyCreated().ConvertError<Guid>();
        }

        if (!StringSanitizer.TrySanitize(command.ContactInfo.Email, out var sanitizedEmail) || sanitizedEmail is null)
        {
            return CustomerErrors.InvalidEmailFormat().ConvertError<Guid>();
        }

        if (await customerStore.EmailExists(sanitizedEmail, ct))
        {
            return CustomerErrors.EmailAlreadyExists().ConvertError<Guid>();
        }

        var customerResult = Customer.Create(
            command.CustomerId,
            new CustomerDefinition(
                CustomerMapper.MapToPersonalInfoDefinition(command.PersonalInfo),
                CustomerMapper.MapToIdentificationInfoDefinition(command.IdentificationInfo),
                CustomerMapper.MapToContactInfoDefinition(command.ContactInfo),
                CustomerMapper.MapToAddressDefinition(command.Address),
                CustomerMapper.MapToPhysicalInfoDefinition(command.PhysicalInfo),
                CustomerMapper.MapToAccommodationPreferencesDefinition(command.AccommodationPreferences),
                CustomerMapper.MapToHealthDefinition(command.EmergencyContact, command.MedicalInfo)),
            DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime));
        if (customerResult.IsFailure)
        {
            return customerResult.ConvertError<Customer, Guid>();
        }

        var customer = customerResult.Value;
        customerStore.Add(customer);
        try
        {
            await unitOfWork.SaveEntities(ct);
        }
        catch (CustomerEmailConflictException)
        {
            return CustomerErrors.EmailAlreadyExists().ConvertError<Guid>();
        }

        return Result.Ok(customer.Id);
    }
}
