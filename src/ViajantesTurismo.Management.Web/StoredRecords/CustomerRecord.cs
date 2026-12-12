using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>Is the customer of the create-customer wizard and of the edit form.</summary>
internal sealed class CustomerRecord(ICustomersApiClient customers)
    : ICreatedRecord<CreateCustomerDto>, IUpdatableRecord<CreateCustomerDto>
{
    /// <inheritdoc />
    public async Task<HttpOutcome> Create(CreateCustomerDto request, CancellationToken ct) => await customers.CreateCustomer(request, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome<CreateCustomerDto>> ReadStored(CreateCustomerDto request, CancellationToken ct)
    {
        var outcome = await customers.GetCustomerById(request.Id, ct);
        return outcome.Find(ToRequest);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Update(CreateCustomerDto request, string entityTag, CancellationToken ct) =>
        await customers.UpdateCustomer(
            request.Id,
            new UpdateCustomerDto
            {
                PersonalInfo = request.PersonalInfo,
                IdentificationInfo = request.IdentificationInfo,
                ContactInfo = request.ContactInfo,
                Address = request.Address,
                PhysicalInfo = request.PhysicalInfo,
                AccommodationPreferences = request.AccommodationPreferences,
                EmergencyContact = request.EmergencyContact,
                MedicalInfo = request.MedicalInfo
            },
            entityTag,
            ct);

    /// <inheritdoc />
    public bool AreSame(CreateCustomerDto first, CreateCustomerDto second) => Comparable(first) == Comparable(second);

    private static CreateCustomerDto Comparable(CreateCustomerDto customer) => customer with
    {
        PersonalInfo = customer.PersonalInfo with
        {
            FirstName = ComparableText.Line(customer.PersonalInfo.FirstName),
            LastName = ComparableText.Line(customer.PersonalInfo.LastName),
            Gender = ComparableText.Line(customer.PersonalInfo.Gender),
            Nationality = ComparableText.Line(customer.PersonalInfo.Nationality),
            Occupation = ComparableText.Line(customer.PersonalInfo.Occupation)
        },
        IdentificationInfo = new IdentificationInfoDto
        {
            NationalId = ComparableText.Line(customer.IdentificationInfo.NationalId),
            IdNationality = ComparableText.Line(customer.IdentificationInfo.IdNationality)
        },
        ContactInfo = new ContactInfoDto
        {
            Email = ComparableText.Email(customer.ContactInfo.Email),
            Mobile = ComparableText.Phone(customer.ContactInfo.Mobile),
            Instagram = ComparableText.Line(customer.ContactInfo.Instagram),
            Facebook = ComparableText.Line(customer.ContactInfo.Facebook)
        },
        Address = new AddressDto
        {
            Street = ComparableText.Line(customer.Address.Street),
            Complement = ComparableText.Line(customer.Address.Complement),
            Neighborhood = ComparableText.Line(customer.Address.Neighborhood),
            PostalCode = ComparableText.Line(customer.Address.PostalCode),
            City = ComparableText.Line(customer.Address.City),
            State = ComparableText.Line(customer.Address.State),
            Country = ComparableText.Line(customer.Address.Country).ToUpperInvariant()
        },
        EmergencyContact = new EmergencyContactDto
        {
            Name = ComparableText.Line(customer.EmergencyContact.Name),
            Mobile = ComparableText.Phone(customer.EmergencyContact.Mobile)
        },
        MedicalInfo = new MedicalInfoDto
        {
            Allergies = ComparableText.Line(customer.MedicalInfo.Allergies),
            AdditionalInfo = ComparableText.Line(customer.MedicalInfo.AdditionalInfo)
        }
    };

    /// <summary>Returns the stored details as the values that a form sends.</summary>
    /// <param name="stored">The stored record.</param>
    public static CreateCustomerDto ToRequest(CustomerDetailsDto stored) => new()
    {
        Id = stored.Id,
        PersonalInfo = stored.PersonalInfo,
        IdentificationInfo = stored.IdentificationInfo,
        ContactInfo = stored.ContactInfo,
        Address = stored.Address,
        PhysicalInfo = stored.PhysicalInfo,
        AccommodationPreferences = stored.AccommodationPreferences,
        EmergencyContact = stored.EmergencyContact,
        MedicalInfo = stored.MedicalInfo
    };
}
