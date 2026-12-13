using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Tours;

/// <summary>
/// Provides predefined tour-related error results.
/// </summary>
public static class TourErrors
{
    /// <summary>Indicates that a supplied key cannot identify a tour.</summary>
    public static Result InvalidTourId() => Result.Invalid(
        detail: "The tour identifier must not be empty.",
        field: "id",
        message: "A tour identifier is required.");

    /// <summary>
    /// Indicates that a booking was not found in the tour.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result BookingNotFound() => Result.NotFound(
        detail: "Booking was not found in this tour.");

    /// <summary>
    /// Indicates that a tour with the specified identifier already exists.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result IdentifierAlreadyExists() => Result.Conflict(
        detail: "A tour with this identifier already exists.");

    /// <summary>
    /// Indicates that the tour identifier is empty or whitespace.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyIdentifier() => Result.Invalid(
        detail: "Tour identifier cannot be empty or whitespace.",
        field: "identifier",
        message: "Identifier is required.");

    /// <summary>
    /// Indicates that the tour identifier exceeds the maximum allowed length.
    /// </summary>
    /// <param name="maxLength">The maximum allowed length.</param>
    /// <param name="actualLength">The actual length provided.</param>
    /// <returns>A Result representing the error.</returns>
    public static Result IdentifierTooLong(int maxLength, int actualLength) => Result.Invalid(
        detail: $"Tour identifier cannot exceed {maxLength} characters. Received: {actualLength} characters.",
        field: "identifier",
        message: $"Identifier cannot exceed {maxLength} characters.");

    /// <summary>
    /// Indicates that the tour name is empty or whitespace.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result EmptyName() => Result.Invalid(
        detail: "Tour name cannot be empty or whitespace.",
        field: "name",
        message: "Name is required.");

    /// <summary>
    /// Indicates that the tour name exceeds the maximum allowed length.
    /// </summary>
    /// <param name="maxLength">The maximum allowed length.</param>
    /// <param name="actualLength">The actual length provided.</param>
    /// <returns>A Result representing the error.</returns>
    public static Result NameTooLong(int maxLength, int actualLength) => Result.Invalid(
        detail: $"Tour name cannot exceed {maxLength} characters. Received: {actualLength} characters.",
        field: "name",
        message: $"Name cannot exceed {maxLength} characters.");

    /// <summary>
    /// Indicates that the tour duration is too short.
    /// </summary>
    /// <param name="minimumDays">The minimum required duration in days.</param>
    /// <param name="actualDays">The actual duration provided.</param>
    /// <returns>A Result representing the error.</returns>
    public static Result DurationTooShort(int minimumDays, double actualDays) => Result.Invalid(
        detail: $"Tour must be at least {minimumDays} days long. Received: {actualDays:F1} days.",
        field: "schedule",
        message: $"Duration must be at least {minimumDays} days.");

    /// <summary>
    /// Indicates that a price value is invalid (negative).
    /// </summary>
    /// <param name="priceType">The type of price (e.g., "Base price", "Single room supplement").</param>
    /// <returns>A Result representing the error.</returns>
    public static Result InvalidPrice(string priceType) => Result.Invalid(
        detail: $"{GetSafePriceType(priceType)} must be greater than or equal to zero.",
        field: "price",
        message: $"{GetSafePriceType(priceType)} must be greater than or equal to zero.");

    /// <summary>Indicates that a pricing currency is not a defined domain selection.</summary>
    /// <returns>A validation failure for the currency field.</returns>
    public static Result InvalidCurrency() => InvalidField.NotDefined("currency", "Currency");

    /// <summary>Indicates that no tour can be priced in the currency chosen for new tours.</summary>
    /// <returns>A validation failure for the default currency field.</returns>
    public static Result InvalidDefaultCurrency() => InvalidField.NotDefined("defaultCurrency", "Default currency");

    /// <summary>
    /// Indicates that a price value exceeds the maximum allowed value.
    /// </summary>
    /// <param name="priceType">The type of price (e.g., "Base price", "Single room supplement").</param>
    /// <returns>A Result representing the error.</returns>
    public static Result PriceTooHigh(string priceType) => Result.Invalid(
        detail: $"{GetSafePriceType(priceType)} exceeds the maximum allowed value.",
        field: "price",
        message: $"{GetSafePriceType(priceType)} exceeds the maximum allowed value.");

    /// <summary>
    /// Indicates that a tour with the specified ID was not found.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result TourNotFound() => Result.NotFound(detail: "Tour was not found.");

    /// <summary>
    /// Indicates that the principal customer and companion cannot be the same person.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result PrincipalAndCompanionCannotBeSame() => Result.Invalid(
        detail: "Principal customer and companion cannot be the same person.",
        field: "companionCustomerId",
        message: "Principal and companion must be different customers.");

    /// <summary>
    /// Indicates that MinCustomers must be a positive integer.
    /// </summary>
    /// <param name="value">The invalid value provided.</param>
    /// <returns>A Result representing the error.</returns>
    public static Result InvalidMinCustomers(int value) => Result.Invalid(
        detail: $"Minimum customers must be between {AdminDomainLimits.MinTourCustomers} and {AdminDomainLimits.MaxTourCustomers}. Received: {value}.",
        field: "minCustomers",
        message: $"Minimum customers must be between {AdminDomainLimits.MinTourCustomers} and {AdminDomainLimits.MaxTourCustomers}.");

    /// <summary>
    /// Indicates that MaxCustomers must be a positive integer.
    /// </summary>
    /// <param name="value">The invalid value provided.</param>
    /// <returns>A Result representing the error.</returns>
    public static Result InvalidMaxCustomers(int value) => Result.Invalid(
        detail: $"Maximum customers must be between {AdminDomainLimits.MinTourCustomers} and {AdminDomainLimits.MaxTourCustomers}. Received: {value}.",
        field: "maxCustomers",
        message: $"Maximum customers must be between {AdminDomainLimits.MinTourCustomers} and {AdminDomainLimits.MaxTourCustomers}.");

    /// <summary>
    /// Indicates that MaxCustomers must be greater than or equal to MinCustomers.
    /// </summary>
    /// <param name="minCustomers">The minimum customers value.</param>
    /// <param name="maxCustomers">The maximum customers value.</param>
    /// <returns>A Result representing the error.</returns>
    public static Result MaxCustomersLessThanMin(int minCustomers, int maxCustomers) => Result.Invalid(
        detail:
        $"Maximum customers ({maxCustomers}) must be greater than or equal to minimum customers ({minCustomers}).",
        field: "maxCustomers",
        message: $"Maximum must be >= minimum ({minCustomers}).");

    /// <summary>
    /// Indicates that the tour is fully booked and cannot accept more bookings.
    /// </summary>
    /// <param name="maxCustomers">The maximum capacity.</param>
    /// <param name="currentCount">The current number of customers.</param>
    /// <returns>A Result representing the error.</returns>
    public static Result TourFullyBooked(int maxCustomers, int currentCount) => Result.Conflict(
        detail:
        $"Tour is fully booked. Maximum capacity: {maxCustomers}, Current bookings: {currentCount}. Cannot accept more bookings.");

    /// <summary>
    /// Indicates that confirming the proposed participant count would exceed tour capacity.
    /// </summary>
    /// <param name="maxCustomers">The maximum capacity.</param>
    /// <param name="currentCount">The current confirmed participant count.</param>
    /// <param name="proposedCount">The proposed confirmed participant count.</param>
    /// <returns>A conflict result.</returns>
    public static Result ConfirmedCapacityExceeded(int maxCustomers, int currentCount, int proposedCount) =>
        Result.Conflict(
            $"The booking would exceed tour capacity. Maximum capacity: {maxCustomers}, "
            + $"Current confirmed participants: {currentCount}, Proposed confirmed participants: {proposedCount}.");

    /// <summary>
    /// Indicates that only pending bookings can be removed.
    /// </summary>
    /// <param name="currentStatus">The current booking status.</param>
    /// <returns>A Result representing the error.</returns>
    public static Result CannotRemoveNonPendingBooking(BookingStatus currentStatus) => Result.Conflict(
        $"Booking has status {currentStatus} and cannot be removed. Only pending bookings can be removed.");

    /// <summary>Indicates that active bookings must be resolved before retirement.</summary>
    public static Result CannotRetireWithActiveBookings() => Result.Conflict(
        detail: "Resolve pending and confirmed bookings before retiring the tour.");

    /// <summary>Indicates that an active operation was attempted on a retired tour.</summary>
    public static Result TourIsRetired() => Result.Conflict(detail: "The tour is retired.");

    /// <summary>Indicates that retirement could not be attributed to an authenticated actor.</summary>
    public static Result InvalidRetirementActor() => Result.Invalid(
        detail: "An authenticated actor is required.",
        field: "actor",
        message: "The retirement could not be attributed.");

    /// <summary>Indicates that a supplied identifier cannot identify a retirement.</summary>
    public static Result InvalidRetirementId() => Result.Invalid(
        detail: "The retirement identifier must not be empty.",
        field: "retirementId",
        message: "A retirement identifier is required.");

    /// <summary>Indicates that a supplied identifier already names another retirement.</summary>
    public static Result RetirementIdAlreadyUsed() => Result.Conflict(
        detail: "This retirement identifier is already in use. Read the tour again, then retry with a new identifier.");

    /// <summary>
    /// Indicates that maximum capacity cannot be reduced below the current number of confirmed bookings.
    /// </summary>
    /// <param name="newMaxCustomers">The new maximum capacity requested.</param>
    /// <param name="currentCustomerCount">The current number of customers with a confirmed or completed booking.</param>
    /// <returns>A Result representing the error.</returns>
    public static Result CannotReduceCapacityBelowCurrentBookings(int newMaxCustomers, int currentCustomerCount) =>
        Result.Invalid(
            detail:
            $"Cannot reduce maximum capacity to {newMaxCustomers}. Tour currently has {currentCustomerCount} confirmed booking(s).",
            field: "maxCustomers",
            message: $"Maximum capacity cannot be less than current bookings ({currentCustomerCount}).");

    /// <summary>
    /// Indicates that the tour identifier cannot be changed because bookings already exist.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result IdentifierCannotBeChangedWithBookings() => Result.Conflict(
        detail: "Tour identifier cannot be changed if bookings exist.");

    /// <summary>
    /// Indicates that the tour currency cannot be changed because bookings already exist.
    /// </summary>
    /// <returns>A Result representing the error.</returns>
    public static Result CurrencyCannotBeChangedWithBookings() => Result.Conflict(
        detail: "Tour currency cannot be changed if bookings exist.");

    private static string GetSafePriceType(string priceType)
    {
        return priceType switch
        {
            "Base price" => "Base price",
            "Single room supplement price" => "Single room supplement price",
            "Regular bike price" => "Regular bike price",
            "E-bike price" => "E-bike price",
            _ => "Tour price"
        };
    }
}
