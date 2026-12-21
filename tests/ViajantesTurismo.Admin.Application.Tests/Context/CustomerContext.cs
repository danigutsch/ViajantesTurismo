using JetBrains.Annotations;
using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Application.Customers;
using ViajantesTurismo.Admin.Application.Customers.CreateCustomer;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Context;

[UsedImplicitly]
public sealed class CustomerContext
{
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
    public string Gender { get; set; } = null!;
    public DateTime BirthDate
    {
        get; set;
    }
    public string Nationality { get; set; } = null!;
    public string Occupation { get; set; } = null!;

    public required Result<PersonalInfo> PersonalInfoResult
    {
        get; set;
    }
    public required Result<IdentificationInfo> IdentificationInfoResult
    {
        get; set;
    }
    public required Result<ContactInfo> ContactInfoResult
    {
        get; set;
    }
    public required Result<PostalAddress> AddressResult
    {
        get; set;
    }
    public required Result<EmergencyContact> EmergencyContactResult
    {
        get; set;
    }
    public Result<PhysicalInfo>? PhysicalInfoResult
    {
        get; set;
    }
    public Result<MedicalInfo>? MedicalInfoResult
    {
        get; set;
    }
    public AccommodationPreferences? AccommodationPreferences
    {
        get; set;
    }

    public required Customer Customer
    {
        get; set;
    }

    public ICollection<Customer> Customers { get; } = [];

    public FakeCustomerStore CustomerStore { get; } = new();
    public FakeUnitOfWork UnitOfWork { get; } = new();
    public CreateCustomerCommandHandler CommandHandler => new(CustomerStore, UnitOfWork, TimeProvider.System);

    public Result<Customer>? CreationResult
    {
        get; set;
    }

    /// <summary>Gets the outcome of every revision a scenario asked for, in order.</summary>
    public ICollection<Result> Revisions { get; } = [];

    public Result<Guid>? CommandResult
    {
        get; set;
    }

    /// <summary>Gets the birth date of the valid person the scenarios start from.</summary>
    public static DateTime ValidBirthDate { get; } = new(1990, 5, 15, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Gets an address that passes every rule; a step changes only the field its case is about.</summary>
    public static AddressDefinition ValidAddress { get; } = new("123 Main St", null, "Downtown", "10001", "New York", "NY", "US");

    /// <summary>Gets today's date as customer rules see it.</summary>
    public static DateOnly Today => DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime);

    /// <summary>Starting state: personal information that passes every rule; a step overrides only what its case changes.</summary>
    public void HaveValidPersonalInformation()
    {
        FirstName = "John";
        LastName = "Smith";
        Gender = "Male";
        BirthDate = ValidBirthDate;
        Nationality = "American";
        Occupation = "Software Engineer";
    }

    /// <summary>Creates personal information from the current fields, as of today.</summary>
    public Result<PersonalInfo> CreatePersonalInfo() =>
        PersonalInfo.Create(FirstName, LastName, Gender, DateOnly.FromDateTime(BirthDate), Nationality, Occupation, Today);

    /// <summary>Gets the definition made of every piece of information the scenario provided.</summary>
    public CustomerDefinition ProvidedDefinition()
    {
        var personal = PersonalInfoResult.Value;
        var identification = IdentificationInfoResult.Value;
        var contact = ContactInfoResult.Value;
        var address = AddressResult.Value;
        var physical = PhysicalInfoResult.ShouldNotBeNull().Value;
        var accommodation = AccommodationPreferences.ShouldNotBeNull();
        var emergency = EmergencyContactResult.Value;
        var medical = MedicalInfoResult.ShouldNotBeNull().Value;

        return new CustomerDefinition(
            new PersonalInfoDefinition(personal.FirstName, personal.LastName, personal.Gender, personal.BirthDate.Value,
                personal.Nationality, personal.Occupation),
            new IdentificationInfoDefinition(identification.NationalId, identification.IdNationality),
            new ContactInfoDefinition(contact.Email.Value, contact.Mobile.Value, contact.Instagram, contact.Facebook),
            new AddressDefinition(address.Street, address.Complement, address.Neighborhood, address.PostalCode,
                address.City, address.State, address.Country.Value),
            new PhysicalInfoDefinition(physical.WeightKg, physical.HeightCentimeters, physical.BikeType),
            new AccommodationPreferencesDefinition(accommodation.RoomType, accommodation.BedType, accommodation.CompanionId),
            new CustomerHealthDefinition(emergency.Name, emergency.Mobile.Value, medical.Allergies, medical.AdditionalInfo));
    }

    /// <summary>Revises the current customer, changing only what <paramref name="change"/> states.</summary>
    public void Revise(Func<CustomerDefinition, CustomerDefinition> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Revisions.Add(Customer.Revise(change(CustomerMapper.MapToDefinition(Customer)), Today));
    }

    /// <summary>Keeps customers a step created so that later steps can book them.</summary>
    public void Remember(IEnumerable<Customer> customers)
    {
        ArgumentNullException.ThrowIfNull(customers);
        foreach (var customer in customers)
        {
            Customers.Add(customer);
        }
    }

    /// <summary>Adds one more customer to book.</summary>
    public void AddAnotherCustomer() =>
        Customers.Add(EntityBuilders.BuildCustomer(new CustomerOptions(
            FirstName: $"AdditionalCustomer{Customers.Count}",
            LastName: "Test")));
}
