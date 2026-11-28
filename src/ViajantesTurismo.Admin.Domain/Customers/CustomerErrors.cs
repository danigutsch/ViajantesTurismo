using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Customers;

/// <summary>
/// Provides predefined customer-related error results.
/// </summary>
public static class CustomerErrors
{
    /// <summary>Indicates that a supplied key cannot identify a customer.</summary>
    public static Result InvalidCustomerId() => Result.Invalid(
        detail: "The customer identifier must not be empty.",
        field: "customerId",
        message: "A customer identifier is required.");

    private const string Mobile = "Mobile";

    /// <summary>Indicates that the bicycle selection is undefined.</summary>
    /// <returns>A validation failure for the bicycle selection.</returns>
    public static Result InvalidBikeType() => Result.Invalid(
        detail: "BikeType must be a defined selection.",
        field: "BikeType",
        message: "BikeType must be a defined selection.");

    /// <summary>Indicates that the room selection is undefined.</summary>
    /// <returns>A validation failure for the room selection.</returns>
    public static Result InvalidRoomType() => Result.Invalid(
        detail: "RoomType must be a defined selection.",
        field: "RoomType",
        message: "RoomType must be a defined selection.");

    /// <summary>Indicates that the bed selection is undefined.</summary>
    /// <returns>A validation failure for the bed selection.</returns>
    public static Result InvalidBedType() => Result.Invalid(
        detail: "BedType must be a defined selection.",
        field: "BedType",
        message: "BedType must be a defined selection.");

    /// <summary>
    /// Indicates that the first name is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyFirstName() => Result.Invalid(
        detail: "First name is required.",
        field: "FirstName",
        message: "First name is required.");

    /// <summary>
    /// Indicates that the last name is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyLastName() => Result.Invalid(
        detail: "Last name is required.",
        field: "LastName",
        message: "Last name is required.");

    /// <summary>
    /// Indicates that the gender is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyGender() => Result.Invalid(
        detail: "Gender is required.",
        field: "Gender",
        message: "Gender is required.");

    /// <summary>
    /// Indicates that the nationality is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyNationality() => Result.Invalid(
        detail: "Nationality is required.",
        field: "Nationality",
        message: "Nationality is required.");

    /// <summary>
    /// Indicates that the occupation is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyOccupation() => Result.Invalid(
        detail: "Occupation is required.",
        field: "Occupation",
        message: "Occupation is required.");

    /// <summary>
    /// Indicates that the birth date is missing.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyBirthDate() => Result.Invalid(
        detail: "Birth date is required.",
        field: "BirthDate",
        message: "Birth date is required.");

    /// <summary>
    /// Indicates that the birth date is in the future.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result FutureBirthDate() => Result.Invalid(
        detail: "Birth date cannot be in the future.",
        field: "BirthDate",
        message: "Birth date cannot be in the future.");

    /// <summary>
    /// Indicates that the first name exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result FirstNameTooLong() => Result.Invalid(
        detail: "First name cannot exceed 128 characters.",
        field: "FirstName",
        message: "First name cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the last name exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result LastNameTooLong() => Result.Invalid(
        detail: "Last name cannot exceed 128 characters.",
        field: "LastName",
        message: "Last name cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the gender exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result GenderTooLong() => Result.Invalid(
        detail: "Gender cannot exceed 64 characters.",
        field: "Gender",
        message: "Gender cannot exceed 64 characters.");

    /// <summary>
    /// Indicates that the nationality exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result NationalityTooLong() => Result.Invalid(
        detail: "Nationality cannot exceed 128 characters.",
        field: "Nationality",
        message: "Nationality cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the occupation exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result OccupationTooLong() => Result.Invalid(
        detail: "Occupation cannot exceed 128 characters.",
        field: "Occupation",
        message: "Occupation cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the email is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyEmail() => Result.Invalid(
        detail: "Email is required.",
        field: "Email",
        message: "Email is required.");

    /// <summary>
    /// Indicates that the email exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmailTooLong() => Result.Invalid(
        detail: "Email cannot exceed 128 characters.",
        field: "Email",
        message: "Email cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the mobile is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyMobile() => Result.Invalid(
        detail: "Mobile is required.",
        field: Mobile,
        message: "Mobile is required.");

    /// <summary>
    /// Indicates that the mobile exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result MobileTooLong() => Result.Invalid(
        detail: "Mobile cannot exceed 64 characters.",
        field: Mobile,
        message: "Mobile cannot exceed 64 characters.");

    /// <summary>
    /// Indicates that the Instagram handle exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result InstagramTooLong() => Result.Invalid(
        detail: "Instagram cannot exceed 64 characters.",
        field: "Instagram",
        message: "Instagram cannot exceed 64 characters.");

    /// <summary>
    /// Indicates that the Facebook profile exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result FacebookTooLong() => Result.Invalid(
        detail: "Facebook cannot exceed 64 characters.",
        field: "Facebook",
        message: "Facebook cannot exceed 64 characters.");

    /// <summary>
    /// Indicates that the national ID is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyNationalId() => Result.Invalid(
        detail: "National ID is required.",
        field: "NationalId",
        message: "National ID is required.");

    /// <summary>
    /// Indicates that the national ID exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result NationalIdTooLong() => Result.Invalid(
        detail: "National ID cannot exceed 64 characters.",
        field: "NationalId",
        message: "National ID cannot exceed 64 characters.");

    /// <summary>
    /// Indicates that the ID nationality is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyIdNationality() => Result.Invalid(
        detail: "ID nationality is required.",
        field: "IdNationality",
        message: "ID nationality is required.");

    /// <summary>
    /// Indicates that the ID nationality exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result IdNationalityTooLong() => Result.Invalid(
        detail: "ID nationality cannot exceed 64 characters.",
        field: "IdNationality",
        message: "ID nationality cannot exceed 64 characters.");

    /// <summary>
    /// Indicates that the street is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyStreet() => Result.Invalid(
        detail: "Street is required.",
        field: "Street",
        message: "Street is required.");

    /// <summary>
    /// Indicates that the street exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result StreetTooLong() => Result.Invalid(
        detail: "Street cannot exceed 128 characters.",
        field: "Street",
        message: "Street cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the complement exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result ComplementTooLong() => Result.Invalid(
        detail: "Complement cannot exceed 128 characters.",
        field: "Complement",
        message: "Complement cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the neighborhood is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyNeighborhood() => Result.Invalid(
        detail: "Neighborhood is required.",
        field: "Neighborhood",
        message: "Neighborhood is required.");

    /// <summary>
    /// Indicates that the neighborhood exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result NeighborhoodTooLong() => Result.Invalid(
        detail: "Neighborhood cannot exceed 128 characters.",
        field: "Neighborhood",
        message: "Neighborhood cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the postal code is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyPostalCode() => Result.Invalid(
        detail: "Postal code is required.",
        field: "PostalCode",
        message: "Postal code is required.");

    /// <summary>
    /// Indicates that the postal code exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result PostalCodeTooLong() => Result.Invalid(
        detail: "Postal code cannot exceed 64 characters.",
        field: "PostalCode",
        message: "Postal code cannot exceed 64 characters.");

    /// <summary>
    /// Indicates that the city is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyCity() => Result.Invalid(
        detail: "City is required.",
        field: "City",
        message: "City is required.");

    /// <summary>
    /// Indicates that the city exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result CityTooLong() => Result.Invalid(
        detail: "City cannot exceed 128 characters.",
        field: "City",
        message: "City cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the state is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyState() => Result.Invalid(
        detail: "State is required.",
        field: "State",
        message: "State is required.");

    /// <summary>
    /// Indicates that the state exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result StateTooLong() => Result.Invalid(
        detail: "State cannot exceed 128 characters.",
        field: "State",
        message: "State cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the country is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyCountry() => Result.Invalid(
        detail: "Country is required.",
        field: "Country",
        message: "Country is required.");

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
    public static Result EmptyEmergencyContactName() => Result.Invalid(
        detail: "Emergency contact name is required.",
        field: "Name",
        message: "Emergency contact name is required.");

    /// <summary>
    /// Indicates that the emergency contact name exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmergencyContactNameTooLong() => Result.Invalid(
        detail: "Emergency contact name cannot exceed 128 characters.",
        field: "Name",
        message: "Emergency contact name cannot exceed 128 characters.");

    /// <summary>
    /// Indicates that the emergency contact mobile is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyEmergencyContactMobile() => Result.Invalid(
        detail: "Emergency contact mobile is required.",
        field: Mobile,
        message: "Emergency contact mobile is required.");

    /// <summary>
    /// Indicates that the emergency contact mobile exceeds maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmergencyContactMobileTooLong() => Result.Invalid(
        detail: "Emergency contact mobile cannot exceed 64 characters.",
        field: Mobile,
        message: "Emergency contact mobile cannot exceed 64 characters.");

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
    public static Result AllergiesTooLong() => Result.Invalid(
        detail: "Allergies cannot exceed 500 characters.",
        field: "Allergies",
        message: "Allergies cannot exceed 500 characters.");

    /// <summary>
    /// Indicates that additional medical info exceeds the maximum length.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result AdditionalInfoTooLong() => Result.Invalid(
        detail: "Additional information cannot exceed 500 characters.",
        field: "AdditionalInfo",
        message: "Additional information cannot exceed 500 characters.");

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
        detail: "A customer with this email already exists.");

    /// <summary>Rejects a second anonymization of a customer.</summary>
    /// <returns>A conflict.</returns>
    public static Result AlreadyAnonymized() => Result.Conflict(detail: "The customer was already anonymized.");

    /// <summary>Rejects a revision of an anonymized customer, which would re-identify the erased person.</summary>
    /// <returns>A conflict.</returns>
    public static Result AnonymizedCustomerCannotBeRevised() =>
        Result.Conflict(detail: "An anonymized customer cannot be revised. Create a new customer instead.");
}
