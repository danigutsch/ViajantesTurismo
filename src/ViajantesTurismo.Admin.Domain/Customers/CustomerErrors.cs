using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Customers;

/// <summary>
/// Provides predefined customer-related error results.
/// </summary>
public static class CustomerErrors
{
    /// <summary>The code of <see cref="EmailAlreadyExists"/>.</summary>
    public const string EmailAlreadyExistsCode = "customer_email_exists";

    /// <summary>Indicates that a supplied key cannot identify a customer.</summary>
    public static Result InvalidCustomerId() => Result.Invalid(
        detail: "The customer identifier must not be empty.",
        field: "id",
        message: "A customer identifier is required.");

    private const string Mobile = "Mobile";

    /// <summary>Indicates that the bicycle selection is undefined.</summary>
    /// <returns>A validation failure for the bicycle selection.</returns>
    public static Result InvalidBikeType() => InvalidField.NotDefined("BikeType");

    /// <summary>Indicates that the room selection is undefined.</summary>
    /// <returns>A validation failure for the room selection.</returns>
    public static Result InvalidRoomType() => InvalidField.NotDefined("RoomType");

    /// <summary>Indicates that the bed selection is undefined.</summary>
    /// <returns>A validation failure for the bed selection.</returns>
    public static Result InvalidBedType() => InvalidField.NotDefined("BedType");

    /// <summary>
    /// Indicates that the gender is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyGender() => InvalidField.Required("Gender");

    /// <summary>
    /// Indicates that the nationality is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyNationality() => InvalidField.Required("Nationality");

    /// <summary>
    /// Indicates that the occupation is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyOccupation() => InvalidField.Required("Occupation");

    /// <summary>
    /// Indicates that the birth date is missing.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyBirthDate() => InvalidField.Required("BirthDate", "Birth date");

    /// <summary>
    /// Indicates that the birth date is in the future.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result FutureBirthDate() => Result.Invalid(
        detail: "Birth date cannot be in the future.",
        field: "BirthDate",
        message: "Birth date cannot be in the future.");

    /// <summary>
    /// Indicates that the gender exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result GenderTooLong() => InvalidField.TooLong("Gender", AdminDomainLimits.MaxDefaultLength);

    /// <summary>
    /// Indicates that the nationality exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result NationalityTooLong() => InvalidField.TooLong("Nationality", AdminDomainLimits.MaxNameLength);

    /// <summary>
    /// Indicates that the occupation exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result OccupationTooLong() => InvalidField.TooLong("Occupation", AdminDomainLimits.MaxNameLength);

    /// <summary>
    /// Indicates that the email is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyEmail() => InvalidField.Required("Email");

    /// <summary>
    /// Indicates that the email exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmailTooLong() => InvalidField.TooLong("Email", AdminDomainLimits.MaxNameLength);

    /// <summary>
    /// Indicates that the mobile is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyMobile() => InvalidField.Required(Mobile, "Mobile");

    /// <summary>
    /// Indicates that the mobile exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result MobileTooLong() => InvalidField.TooLong(Mobile, AdminDomainLimits.MaxDefaultLength, "Mobile");

    /// <summary>
    /// Indicates that the Instagram handle exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result InstagramTooLong() => InvalidField.TooLong("Instagram", AdminDomainLimits.MaxDefaultLength);

    /// <summary>
    /// Indicates that the Facebook profile exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result FacebookTooLong() => InvalidField.TooLong("Facebook", AdminDomainLimits.MaxDefaultLength);

    /// <summary>
    /// Indicates that the national ID is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyNationalId() => InvalidField.Required("NationalId", "National ID");

    /// <summary>
    /// Indicates that the national ID exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result NationalIdTooLong() => InvalidField.TooLong("NationalId", AdminDomainLimits.MaxDefaultLength, "National ID");

    /// <summary>
    /// Indicates that the ID nationality is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyIdNationality() => InvalidField.Required("IdNationality", "ID nationality");

    /// <summary>
    /// Indicates that the ID nationality exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result IdNationalityTooLong() => InvalidField.TooLong("IdNationality", AdminDomainLimits.MaxDefaultLength, "ID nationality");

    /// <summary>
    /// Indicates that the street is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyStreet() => InvalidField.Required("Street");

    /// <summary>
    /// Indicates that the street exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result StreetTooLong() => InvalidField.TooLong("Street", AdminDomainLimits.MaxNameLength);

    /// <summary>
    /// Indicates that the complement exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result ComplementTooLong() => InvalidField.TooLong("Complement", AdminDomainLimits.MaxNameLength);

    /// <summary>
    /// Indicates that the neighborhood is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyNeighborhood() => InvalidField.Required("Neighborhood");

    /// <summary>
    /// Indicates that the neighborhood exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result NeighborhoodTooLong() => InvalidField.TooLong("Neighborhood", AdminDomainLimits.MaxNameLength);

    /// <summary>
    /// Indicates that the postal code is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyPostalCode() => InvalidField.Required("PostalCode", "Postal code");

    /// <summary>
    /// Indicates that the postal code exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result PostalCodeTooLong() => InvalidField.TooLong("PostalCode", AdminDomainLimits.MaxDefaultLength, "Postal code");

    /// <summary>
    /// Indicates that the city is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyCity() => InvalidField.Required("City");

    /// <summary>
    /// Indicates that the city exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result CityTooLong() => InvalidField.TooLong("City", AdminDomainLimits.MaxNameLength);

    /// <summary>
    /// Indicates that the state is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyState() => InvalidField.Required("State");

    /// <summary>
    /// Indicates that the state exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result StateTooLong() => InvalidField.TooLong("State", AdminDomainLimits.MaxNameLength);

    /// <summary>
    /// Indicates that the country is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyCountry() => InvalidField.Required("Country");

    /// <summary>
    /// Indicates that the country is not an officially assigned ISO 3166-1 alpha-2 code.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result InvalidCountry() => Result.Invalid(
        detail: "Country must be an ISO 3166-1 alpha-2 code, such as BR.",
        field: "Country",
        message: "Country must be an ISO 3166-1 alpha-2 code, such as BR.");

    /// <summary>
    /// Indicates that the emergency contact name is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyEmergencyContactName() => InvalidField.Required("Name", "Emergency contact name");

    /// <summary>
    /// Indicates that the emergency contact name exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmergencyContactNameTooLong() => InvalidField.TooLong("Name", AdminDomainLimits.MaxNameLength, "Emergency contact name");

    /// <summary>
    /// Indicates that the emergency contact mobile is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyEmergencyContactMobile() => InvalidField.Required(Mobile, "Emergency contact mobile");

    /// <summary>
    /// Indicates that the emergency contact mobile exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmergencyContactMobileTooLong() => InvalidField.TooLong(Mobile, AdminDomainLimits.MaxDefaultLength, "Emergency contact mobile");

    /// <summary>
    /// Indicates that the weight is invalid (must be between 1 and 500 kg).
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result InvalidWeight() => Result.Invalid(
        detail: "Weight must be between 1 and 500 kilograms.",
        field: "WeightKg",
        message: "Weight must be between 1 and 500 kilograms.");

    /// <summary>
    /// Indicates that the height is invalid (must be between 50 and 300 cm).
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result InvalidHeight() => Result.Invalid(
        detail: "Height must be between 50 and 300 centimeters.",
        field: "HeightCentimeters",
        message: "Height must be between 50 and 300 centimeters.");

    /// <summary>
    /// Indicates that allergies text exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result AllergiesTooLong() => InvalidField.TooLong("Allergies", AdminDomainLimits.MaxMedicalInfoLength);

    /// <summary>
    /// Indicates that additional medical info exceeds the maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result AdditionalInfoTooLong() => InvalidField.TooLong("AdditionalInfo", AdminDomainLimits.MaxMedicalInfoLength, "Additional information");

    /// <summary>
    /// Indicates that a customer with the specified ID was not found.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result CustomerNotFound() => Result.NotFound(detail: "Customer was not found.");

    /// <summary>
    /// Indicates that the email format is invalid.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result InvalidEmailFormat() => Result.Invalid(
        detail: "Email must be in a valid format (e.g., user@example.com).",
        field: "Email",
        message: "Email must be in a valid format (e.g., user@example.com).");

    /// <summary>
    /// Indicates that the mobile phone format is invalid.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result InvalidPhoneFormat() => Result.Invalid(
        detail: "Mobile must be a phone number of 7 to 15 digits, optionally led by +, separated only by spaces, hyphens, dots or parentheses.",
        field: Mobile,
        message: "Mobile must be a phone number of 7 to 15 digits, optionally led by +, separated only by spaces, hyphens, dots or parentheses.");

    /// <summary>
    /// Indicates that the emergency contact mobile phone is not a phone number.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result InvalidEmergencyContactPhoneFormat() => Result.Invalid(
        detail: "Emergency contact mobile must be a phone number of 7 to 15 digits, optionally led by +, separated only by spaces, hyphens, dots or parentheses.",
        field: Mobile,
        message: "Emergency contact mobile must be a phone number of 7 to 15 digits, optionally led by +, separated only by spaces, hyphens, dots or parentheses.");

    /// <summary>
    /// Indicates that the customer is too young (minimum age is 10 years).
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result AgeTooYoung() => Result.Invalid(
        detail: "Customer must meet the minimum age requirement.",
        field: "BirthDate",
        message: "Customer must meet the minimum age requirement.");

    /// <summary>
    /// Indicates that a customer with the specified email already exists.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmailAlreadyExists() => Result.Conflict(
        detail: "A customer with this email already exists.",
        code: EmailAlreadyExistsCode);

    /// <summary>Rejects a second anonymization of a customer.</summary>
    /// <returns>A conflict.</returns>
    public static Result AlreadyAnonymized() => Result.Conflict(detail: "The customer was already anonymized.");

    /// <summary>Rejects a revision of an anonymized customer, which would re-identify the erased person.</summary>
    /// <returns>A conflict.</returns>
    public static Result AnonymizedCustomerCannotBeRevised() =>
        Result.Conflict(detail: "An anonymized customer cannot be revised. Create a new customer instead.");

    /// <summary>Rejects an anonymized customer as a traveler, because nobody can be reached or identified any more.</summary>
    /// <returns>A conflict.</returns>
    public static Result AnonymizedCustomerCannotBeBooked() =>
        Result.Conflict(detail: "An anonymized customer cannot be booked. Create a new customer instead.");
}
