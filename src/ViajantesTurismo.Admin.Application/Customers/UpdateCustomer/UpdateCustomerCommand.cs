using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Customers.UpdateCustomer;

/// <summary>
/// Command to update an existing customer's information.
/// </summary>
/// <param name="CustomerId">The customer to update.</param>
/// <param name="IsExpectedVersion">Returns whether a stored version is the one that the caller edited.</param>
/// <param name="PersonalInfo">The personal information.</param>
/// <param name="IdentificationInfo">The identification document.</param>
/// <param name="ContactInfo">The contact information.</param>
/// <param name="Address">The address.</param>
/// <param name="PhysicalInfo">The physical information.</param>
/// <param name="AccommodationPreferences">The accommodation preferences.</param>
/// <param name="EmergencyContact">The emergency contact.</param>
/// <param name="MedicalInfo">The medical information.</param>
public sealed record UpdateCustomerCommand(
    Guid CustomerId,
    Func<long, bool> IsExpectedVersion,
    PersonalInfoDto PersonalInfo,
    IdentificationInfoDto IdentificationInfo,
    ContactInfoDto ContactInfo,
    AddressDto Address,
    PhysicalInfoDto PhysicalInfo,
    AccommodationPreferencesDto AccommodationPreferences,
    EmergencyContactDto EmergencyContact,
    MedicalInfoDto MedicalInfo) : ICommand<Result>;
