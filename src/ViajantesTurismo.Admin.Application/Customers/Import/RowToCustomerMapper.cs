using SharedKernel.BuildingBlocks;
using System.Globalization;
using ViajantesTurismo.Admin.Application.Import;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Shared;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Customers.Import;

/// <summary>
/// Maps row data to validated domain objects.
/// </summary>
public static class RowToCustomerMapper
{
    /// <summary>
    /// Maps a row to a fully validated <see cref="Customer"/>.
    /// </summary>
    /// <param name="document">Document that provides header-to-column mapping.</param>
    /// <param name="row">Data row to map.</param>
    /// <param name="today">The UTC business date captured for this import.</param>
    /// <returns>A result containing the mapped <see cref="Customer"/> or validation errors.</returns>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="document"/> or <paramref name="row"/> is null.
    /// </exception>
    public static Result<Customer> MapCustomer(IImportDocument document, IImportRow row, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(row);

        var personalInfoResult = MapPersonalInfo(document, row, today);
        var identificationInfoResult = MapIdentificationInfo(document, row);
        var contactInfoResult = MapContactInfo(document, row);
        var addressResult = MapAddress(document, row);
        var physicalInfoResult = MapPhysicalInfo(document, row);
        var accommodationPreferencesResult = MapAccommodationPreferences(document, row);
        var emergencyContactResult = MapEmergencyContact(document, row);
        var medicalInfoResult = MapMedicalInfo(document, row);

        var errors = new ValidationErrors();
        AddFailure(errors, personalInfoResult);
        AddFailure(errors, identificationInfoResult);
        AddFailure(errors, contactInfoResult);
        AddFailure(errors, addressResult);
        AddFailure(errors, physicalInfoResult);
        AddFailure(errors, accommodationPreferencesResult);
        AddFailure(errors, emergencyContactResult);
        AddFailure(errors, medicalInfoResult);

        if (errors.HasErrors)
        {
            return errors.ToResult<Customer>();
        }

        var personal = personalInfoResult.Value;
        var address = addressResult.Value;
        return Customer.Create(
            Guid.CreateVersion7(),
            new CustomerDefinition(
                new PersonalInfoDefinition(personal.FirstName, personal.LastName, personal.Gender, personal.BirthDate.Value,
                    personal.Nationality, personal.Occupation),
                new IdentificationInfoDefinition(identificationInfoResult.Value.NationalId,
                    identificationInfoResult.Value.IdNationality),
                new ContactInfoDefinition(contactInfoResult.Value.Email.Value, contactInfoResult.Value.Mobile.Value,
                    contactInfoResult.Value.Instagram, contactInfoResult.Value.Facebook),
                new AddressDefinition(address.Street, address.Complement, address.Neighborhood, address.PostalCode,
                    address.City, address.State, address.Country.Value),
                new PhysicalInfoDefinition(physicalInfoResult.Value.WeightKg, physicalInfoResult.Value.HeightCentimeters,
                    physicalInfoResult.Value.BikeType),
                new AccommodationPreferencesDefinition(accommodationPreferencesResult.Value.RoomType,
                    accommodationPreferencesResult.Value.BedType, accommodationPreferencesResult.Value.CompanionId),
                new CustomerHealthDefinition(emergencyContactResult.Value.Name, emergencyContactResult.Value.Mobile.Value,
                    medicalInfoResult.Value.Allergies, medicalInfoResult.Value.AdditionalInfo)),
            today);
    }

    private static void AddFailure<T>(ValidationErrors errors, Result<T> result) where T : notnull
    {
        if (result.IsFailure)
        {
            errors.Add(result);
        }
    }

    private static Result<PersonalInfo> MapPersonalInfo(IImportDocument document, IImportRow row, DateOnly today)
    {
        var errors = new ValidationErrors();

        var firstName = GetRequired(document, row, ImportHeaders.FirstName, errors);
        var lastName = GetRequired(document, row, ImportHeaders.LastName, errors);
        var gender = GetRequired(document, row, ImportHeaders.Gender, errors);
        var birthDateText = GetRequired(document, row, ImportHeaders.BirthDate, errors);
        var nationality = GetRequired(document, row, ImportHeaders.Nationality, errors);
        var occupation = GetRequired(document, row, ImportHeaders.Occupation, errors);

        DateOnly birthDate = default;
        if (!string.IsNullOrWhiteSpace(birthDateText)
            && !DateOnly.TryParseExact(
                birthDateText,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out birthDate))
        {
            errors.Add(Result.Invalid(
                detail: "BirthDate has invalid format.",
                field: ImportHeaders.BirthDate,
                message: "BirthDate has invalid format."));
        }

        if (errors.HasErrors)
        {
            return errors.ToResult<PersonalInfo>();
        }

        return PersonalInfo.Create(
            firstName!,
            lastName!,
            gender!,
            birthDate,
            nationality!,
            occupation!,
            today);
    }

    private static Result<IdentificationInfo> MapIdentificationInfo(IImportDocument document, IImportRow row)
    {
        var errors = new ValidationErrors();
        var nationalId = GetRequired(document, row, ImportHeaders.NationalId, errors);
        var idNationality = GetRequired(document, row, ImportHeaders.IdNationality, errors);

        if (errors.HasErrors)
        {
            return errors.ToResult<IdentificationInfo>();
        }

        return IdentificationInfo.Create(nationalId!, idNationality!);
    }

    private static Result<ContactInfo> MapContactInfo(IImportDocument document, IImportRow row)
    {
        var errors = new ValidationErrors();
        var email = GetRequired(document, row, ImportHeaders.Email, errors);
        var mobile = GetRequired(document, row, ImportHeaders.Mobile, errors);

        row.TryGetByHeader(document.Headers, ImportHeaders.Instagram, out var instagram);
        row.TryGetByHeader(document.Headers, ImportHeaders.Facebook, out var facebook);

        if (errors.HasErrors)
        {
            return errors.ToResult<ContactInfo>();
        }

        return ContactInfo.Create(email!, mobile!, instagram, facebook);
    }

    private static Result<PostalAddress> MapAddress(IImportDocument document, IImportRow row)
    {
        var errors = new ValidationErrors();

        var street = GetRequired(document, row, ImportHeaders.Street, errors);
        row.TryGetByHeader(document.Headers, ImportHeaders.Complement, out var complement);
        var neighborhood = GetRequired(document, row, ImportHeaders.Neighborhood, errors);
        var postalCode = GetRequired(document, row, ImportHeaders.PostalCode, errors);
        var city = GetRequired(document, row, ImportHeaders.City, errors);
        var state = GetRequired(document, row, ImportHeaders.State, errors);
        var country = GetRequired(document, row, ImportHeaders.Country, errors);

        if (errors.HasErrors)
        {
            return errors.ToResult<PostalAddress>();
        }

        return new AddressDefinition(street, complement, neighborhood, postalCode, city, state, country).ToPostalAddress();
    }

    private static Result<PhysicalInfo> MapPhysicalInfo(IImportDocument document, IImportRow row)
    {
        var errors = new ValidationErrors();

        var weightKgText = GetRequired(document, row, ImportHeaders.WeightKg, errors);
        var heightCentimetersText = GetRequired(document, row, ImportHeaders.HeightCentimeters, errors);
        var bikeTypeText = GetRequired(document, row, ImportHeaders.BikeType, errors);

        decimal weightKg = 0;
        if (!string.IsNullOrWhiteSpace(weightKgText)
            && !TryParseWeight(weightKgText, out weightKg))
        {
            errors.Add(Result.Invalid(
                detail: "WeightKg has invalid format.",
                field: ImportHeaders.WeightKg,
                message: "WeightKg has invalid format."));
        }

        var heightCentimeters = 0;
        if (!string.IsNullOrWhiteSpace(heightCentimetersText)
            && !int.TryParse(heightCentimetersText, NumberStyles.Integer, CultureInfo.InvariantCulture, out heightCentimeters))
        {
            errors.Add(Result.Invalid(
                detail: "HeightCentimeters has invalid format.",
                field: ImportHeaders.HeightCentimeters,
                message: "HeightCentimeters has invalid format."));
        }

        BikeType bikeType = default;
        if (!string.IsNullOrWhiteSpace(bikeTypeText)
            && !Enum.TryParse(bikeTypeText, true, out bikeType))
        {
            errors.Add(Result.Invalid(
                detail: "BikeType has invalid format.",
                field: ImportHeaders.BikeType,
                message: "BikeType has invalid format."));
        }

        if (errors.HasErrors)
        {
            return errors.ToResult<PhysicalInfo>();
        }

        return PhysicalInfo.Create(weightKg, heightCentimeters, bikeType);
    }

    /// <summary>Reads a weight with a decimal point or a decimal comma. It has no group separators, so 49,5 can only mean 49.5.</summary>
    private static bool TryParseWeight(string text, out decimal weightKg) =>
        decimal.TryParse(
            text.Replace(',', '.'),
            NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out weightKg);

    private static Result<AccommodationPreferences> MapAccommodationPreferences(IImportDocument document, IImportRow row)
    {
        var errors = new ValidationErrors();

        var roomTypeText = GetRequired(document, row, ImportHeaders.RoomType, errors);
        var bedTypeText = GetRequired(document, row, ImportHeaders.BedType, errors);
        row.TryGetByHeader(document.Headers, ImportHeaders.CompanionId, out var companionIdText);

        RoomType roomType = default;
        if (!string.IsNullOrWhiteSpace(roomTypeText)
            && !Enum.TryParse(roomTypeText, true, out roomType))
        {
            errors.Add(Result.Invalid(
                detail: "RoomType has invalid format.",
                field: ImportHeaders.RoomType,
                message: "RoomType has invalid format."));
        }

        BedType bedType = default;
        if (!string.IsNullOrWhiteSpace(bedTypeText)
            && !Enum.TryParse(bedTypeText, true, out bedType))
        {
            errors.Add(Result.Invalid(
                detail: "BedType has invalid format.",
                field: ImportHeaders.BedType,
                message: "BedType has invalid format."));
        }

        Guid? companionId = null;
        if (!string.IsNullOrWhiteSpace(companionIdText))
        {
            if (Guid.TryParse(companionIdText, out var parsedCompanionId))
            {
                companionId = parsedCompanionId;
            }
            else
            {
                errors.Add(Result.Invalid(
                    detail: "CompanionId has invalid format.",
                    field: ImportHeaders.CompanionId,
                    message: "CompanionId has invalid format."));
            }
        }

        if (errors.HasErrors)
        {
            return errors.ToResult<AccommodationPreferences>();
        }

        return AccommodationPreferences.Create(roomType, bedType, companionId);
    }

    private static Result<EmergencyContact> MapEmergencyContact(IImportDocument document, IImportRow row)
    {
        var errors = new ValidationErrors();

        var emergencyContactName = GetRequired(document, row, ImportHeaders.EmergencyContactName, errors);
        var emergencyContactMobile = GetRequired(document, row, ImportHeaders.EmergencyContactMobile, errors);

        if (errors.HasErrors)
        {
            return errors.ToResult<EmergencyContact>();
        }

        return EmergencyContact.Create(emergencyContactName, emergencyContactMobile);
    }

    private static Result<MedicalInfo> MapMedicalInfo(IImportDocument document, IImportRow row)
    {
        row.TryGetByHeader(document.Headers, ImportHeaders.Allergies, out var allergies);
        row.TryGetByHeader(document.Headers, ImportHeaders.AdditionalInfo, out var additionalInfo);
        return MedicalInfo.Create(allergies, additionalInfo);
    }

    private static string? GetRequired(IImportDocument document, IImportRow row, string headerName, ValidationErrors errors)
    {
        if (row.TryGetByHeader(document.Headers, headerName, out var value))
        {
            return value;
        }

        errors.Add(Result.Invalid(
            detail: $"Required header '{headerName}' is missing.",
            field: "headers",
            message: $"Required header '{headerName}' is missing."));

        return null;
    }
}
