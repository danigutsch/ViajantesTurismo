using JetBrains.Annotations;
using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Customers;

/// <summary>
/// Represents a customer entity.
/// </summary>
[GenerateModelSupport(Identity = true)]
public sealed partial class Customer : IEntity<Guid>
{
    private Customer(
        Guid id,
        PersonalInfo personalInfo,
        IdentificationInfo identificationInfo,
        ContactInfo contactInfo,
        Address address,
        PhysicalInfo physicalInfo,
        AccommodationPreferences accommodationPreferences,
        CustomerHealthInfo healthInfo)
    {
        Id = id;
        PersonalInfo = personalInfo;
        IdentificationInfo = identificationInfo;
        ContactInfo = contactInfo;
        Address = address;
        PhysicalInfo = physicalInfo;
        AccommodationPreferences = accommodationPreferences;
        EmergencyContact = healthInfo.EmergencyContact;
        MedicalInfo = healthInfo.MedicalInfo;
    }

    /// <summary>
    /// DO NOT USE. This constructor is required by Entity Framework Core for materialization.
    /// </summary>
    [UsedImplicitly]
    private Customer()
    {
    }

    /// <summary>Unique customer identifier.</summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>Version of the customer, which every stored change of the customer or one of its parts raises.</summary>
    /// <remarks>The save raises it, so a method of the customer never does.</remarks>
    public long Version { get; private set; } = 1;

    /// <summary>Personal information.</summary>
    public PersonalInfo PersonalInfo { get; private set; } = default!;

    /// <summary>Identification information.</summary>
    public IdentificationInfo IdentificationInfo { get; private set; } = default!;

    /// <summary>Contact information.</summary>
    public ContactInfo ContactInfo { get; private set; } = default!;

    /// <summary>Physical address.</summary>
    public Address Address { get; private set; } = default!;

    /// <summary>Physical characteristics and bike preferences.</summary>
    public PhysicalInfo PhysicalInfo { get; private set; } = default!;

    /// <summary>Accommodation preferences.</summary>
    public AccommodationPreferences AccommodationPreferences { get; private set; } = default!;

    /// <summary>Emergency contact information.</summary>
    public EmergencyContact EmergencyContact { get; private set; } = default!;

    /// <summary>Medical information and allergies.</summary>
    public MedicalInfo MedicalInfo { get; private set; } = default!;

    /// <summary>The placeholder that replaces every identifying text value of an anonymized customer.</summary>
    public const string AnonymizedText = "Anonymized";

    private const string AnonymizedMobile = "+10000000000";

    /// <summary>When the customer was irreversibly anonymized after an approved erasure, or <see langword="null" />.</summary>
    public DateTimeOffset? AnonymizedAt
    {
        get; private set;
    }

    /// <summary>Gets whether the customer was anonymized.</summary>
    public bool IsAnonymized => AnonymizedAt is not null;

    /// <summary>Checks that the customer can travel on a booking.</summary>
    /// <returns>Success, or a conflict when the customer was anonymized.</returns>
    public Result CheckBookable() => IsAnonymized ? CustomerErrors.AnonymizedCustomerCannotBeBooked() : Result.Ok();

    /// <summary>
    /// Creates a customer after validating every profile value.
    /// </summary>
    /// <param name="id">The customer identifier chosen by the caller.</param>
    /// <param name="definition">The requested profile values.</param>
    /// <param name="today">The current business date, used to validate the birth date.</param>
    /// <returns>A Result containing the new customer, or every validation failure.</returns>
    public static Result<Customer> Create(Guid id, CustomerDefinition definition, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var personalInfoResult = CreatePersonalInfo(definition.PersonalInfo, today);
        var identificationInfoResult = IdentificationInfo.Create(
            definition.IdentificationInfo.NationalId,
            definition.IdentificationInfo.IdNationality);
        var contact = definition.ContactInfo;
        var contactInfoResult = ContactInfo.Create(contact.Email, contact.Mobile, contact.Instagram, contact.Facebook);
        var addressResult = CreateAddress(definition.Address);
        var physical = definition.PhysicalInfo;
        var physicalInfoResult = PhysicalInfo.Create(physical.WeightKg, physical.HeightCentimeters, physical.BikeType);
        var health = definition.HealthInfo;
        var emergencyContactResult = EmergencyContact.Create(health.EmergencyContactName, health.EmergencyContactMobile);
        var medicalInfoResult = MedicalInfo.Create(health.Allergies, health.AdditionalInfo);
        var accommodation = definition.AccommodationPreferences;
        var accommodationPreferencesResult = AccommodationPreferences.Create(
            accommodation.RoomType,
            accommodation.BedType,
            accommodation.CompanionId);

        var errors = new ValidationErrors();
        if (id == Guid.Empty)
        {
            errors.Add(CustomerErrors.InvalidCustomerId());
        }

        AddIfFailure(errors, personalInfoResult);
        AddIfFailure(errors, identificationInfoResult);
        AddIfFailure(errors, contactInfoResult);
        AddIfFailure(errors, addressResult);
        AddIfFailure(errors, physicalInfoResult);
        AddIfFailure(errors, emergencyContactResult);
        AddIfFailure(errors, medicalInfoResult);
        AddIfFailure(errors, accommodationPreferencesResult);

        if (errors.HasErrors)
        {
            return errors.ToResult<Customer>();
        }

        return Result.Ok(new Customer(
            id,
            personalInfoResult.Value,
            identificationInfoResult.Value,
            contactInfoResult.Value,
            addressResult.Value,
            physicalInfoResult.Value,
            accommodationPreferencesResult.Value,
            new CustomerHealthInfo(emergencyContactResult.Value, medicalInfoResult.Value)));
    }

    private static Result<PersonalInfo> CreatePersonalInfo(PersonalInfoDefinition personal, DateOnly today) =>
        PersonalInfo.Create(
            personal.FirstName,
            personal.LastName,
            personal.Gender,
            personal.BirthDate,
            personal.Nationality,
            personal.Occupation,
            today);

    private static Result<Address> CreateAddress(AddressDefinition address) =>
        Address.Create(
            address.Street,
            address.Complement,
            address.Neighborhood,
            address.PostalCode,
            address.City,
            address.State,
            address.Country);

    /// <summary>
    /// Revises the whole customer profile at once.
    /// </summary>
    /// <remarks>
    /// Every value is validated before any change is applied, so a failure leaves the customer unchanged and
    /// reports every invalid value.
    /// </remarks>
    /// <param name="definition">The revised profile values.</param>
    /// <param name="today">The current business date, used to validate the birth date.</param>
    /// <returns>A Result indicating success or every validation failure.</returns>
    public Result Revise(CustomerDefinition definition, DateOnly today)
    {
        if (IsAnonymized)
        {
            return CustomerErrors.AnonymizedCustomerCannotBeRevised();
        }

        var revisedResult = Create(Id, definition, today);
        if (revisedResult.IsFailure)
        {
            return revisedResult.ConvertError();
        }

        var revised = revisedResult.Value;
        PersonalInfo = revised.PersonalInfo;
        IdentificationInfo = revised.IdentificationInfo;
        ContactInfo = revised.ContactInfo;
        Address = revised.Address;
        PhysicalInfo = revised.PhysicalInfo;
        AccommodationPreferences = revised.AccommodationPreferences;
        EmergencyContact = revised.EmergencyContact;
        MedicalInfo = revised.MedicalInfo;
        return Result.Ok();
    }

    /// <summary>
    /// Irreversibly anonymizes the profile after an approved erasure. Names, identification, contact details, address
    /// lines, measurements, health data, the emergency contact and the companion link are replaced by fixed placeholders;
    /// the e-mail address becomes a unique address in the reserved <c>.invalid</c> domain. Only the country, bike, room and
    /// bed choices are kept, as coarse values that identify nobody.
    /// </summary>
    /// <param name="at">The UTC anonymization instant.</param>
    /// <returns>Success, or a conflict when the customer was already anonymized.</returns>
    public Result Anonymize(DateTimeOffset at)
    {
        if (IsAnonymized)
        {
            return CustomerErrors.AlreadyAnonymized();
        }

        var placeholder = new CustomerDefinition(
            new PersonalInfoDefinition(AnonymizedText, AnonymizedText, AnonymizedText, new DateOnly(1900, 1, 1), AnonymizedText, AnonymizedText),
            new IdentificationInfoDefinition(AnonymizedText, AnonymizedText),
            new ContactInfoDefinition($"anonymized-{Id:N}@anonymized.invalid", AnonymizedMobile, null, null),
            new AddressDefinition(AnonymizedText, null, AnonymizedText, "00000", AnonymizedText, AnonymizedText, Address.Country.Value),
            new PhysicalInfoDefinition(AdminDomainLimits.MinWeightKg, AdminDomainLimits.MinHeightCm, PhysicalInfo.BikeType),
            new AccommodationPreferencesDefinition(AccommodationPreferences.RoomType, AccommodationPreferences.BedType, null),
            new CustomerHealthDefinition(AnonymizedText, AnonymizedMobile, null, null));
        var revised = Revise(placeholder, DateOnly.FromDateTime(at.UtcDateTime));
        if (revised.IsFailure)
        {
            return revised;
        }

        AnonymizedAt = at;
        return Result.Ok();
    }

    private static void AddIfFailure<T>(ValidationErrors errors, Result<T> result)
        where T : notnull
    {
        if (result.IsFailure)
        {
            errors.Add(result);
        }
    }
}
