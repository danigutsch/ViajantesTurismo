using ViajantesTurismo.Admin.Application.Customers.CreateCustomer;
using ViajantesTurismo.Admin.Application.Customers.UpdateCustomer;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers;

/// <summary>Builds customer commands from the contract DTOs, so that a test states only what differs.</summary>
internal static class CustomerCommands
{
    /// <summary>Creates a command that creates a customer with the DTO's details and a new identifier.</summary>
    public static CreateCustomerCommand Create(CreateCustomerDto dto) => new(
        Guid.CreateVersion7(),
        dto.PersonalInfo,
        dto.IdentificationInfo,
        dto.ContactInfo,
        dto.Address,
        dto.PhysicalInfo,
        dto.AccommodationPreferences,
        dto.EmergencyContact,
        dto.MedicalInfo);

    /// <summary>Creates a command that replaces the customer's details with the DTO's, whatever its version.</summary>
    public static UpdateCustomerCommand Update(Guid customerId, UpdateCustomerDto dto) => new(
        customerId,
        static _ => true,
        dto.PersonalInfo,
        dto.IdentificationInfo,
        dto.ContactInfo,
        dto.Address,
        dto.PhysicalInfo,
        dto.AccommodationPreferences,
        dto.EmergencyContact,
        dto.MedicalInfo);
}
