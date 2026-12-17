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
    /// Indicates that the neighborhood is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyNeighborhood() => InvalidField.Required("Neighborhood");

    /// <summary>
    /// Indicates that the state is empty.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyState() => InvalidField.Required("State");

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
