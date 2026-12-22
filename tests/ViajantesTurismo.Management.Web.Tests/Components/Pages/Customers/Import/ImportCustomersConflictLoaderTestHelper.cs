namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>Test data helper for the import conflict loader tests.</summary>
internal static class ImportCustomersConflictLoaderTestHelper
{
    /// <summary>Builds the list entry of an existing customer with the given id and email, named ExistingFirst unless told otherwise.</summary>
    public static GetCustomerDto BuildExistingCustomer(Guid customerId, string email, string lastName = "ExistingLast", string firstName = "ExistingFirst")
    {
        return new GetCustomerDto
        {
            Id = customerId,
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            Mobile = "+551111111111",
            Nationality = "Brazilian",
            BikeType = BikeTypeDto.Regular,
        };
    }

    /// <summary>Builds complete existing-customer details with the given id, email and last name.</summary>
    public static CustomerDetailsDto BuildCustomerDetails(Guid customerId, string email, string lastName)
    {
        return new CustomerDetailsDto
        {
            Id = customerId,
            PersonalInfo = new PersonalInfoDto
            {
                FirstName = "ExistingFirst",
                LastName = lastName,
                Gender = "Female",
                BirthDate = DateOnly.FromDateTime(new DateTime(1990, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)),
                Nationality = "Brazilian",
                Occupation = "Engineer",
            },
            IdentificationInfo = new IdentificationInfoDto
            {
                NationalId = "A123",
                IdNationality = "Brazilian",
            },
            ContactInfo = new ContactInfoDto
            {
                Email = email,
                Mobile = "+551111111111",
                Instagram = null,
                Facebook = null,
            },
            Address = new AddressDto
            {
                Street = "Rua A",
                Complement = null,
                Neighborhood = "Centro",
                PostalCode = "01000-000",
                City = "São Paulo",
                State = "SP",
                Country = "BR",
            },
            PhysicalInfo = new PhysicalInfoDto
            {
                WeightKg = 70,
                HeightCentimeters = 170,
                BikeType = BikeTypeDto.Regular,
            },
            AccommodationPreferences = new AccommodationPreferencesDto
            {
                RoomType = RoomTypeDto.DoubleOccupancy,
                BedType = BedTypeDto.SingleBed,
                CompanionId = null,
            },
            EmergencyContact = new EmergencyContactDto
            {
                Name = "Emergency Contact",
                Mobile = "+55222222222",
            },
            MedicalInfo = new MedicalInfoDto
            {
                Allergies = null,
                AdditionalInfo = null,
            },
        };
    }
}
