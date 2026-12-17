using SharedKernel.BuildingBlocks;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Customers;

/// <summary>
/// Validates a customer phone number with <see cref="PhoneNumber"/> and reports failures as the customer error of the
/// field being validated, so each form field keeps its own message.
/// </summary>
internal static class CustomerPhoneNumbers
{
    /// <summary>Creates the phone number or adds the matching field error.</summary>
    /// <param name="errors">The collected validation errors.</param>
    /// <param name="value">The raw input.</param>
    /// <param name="label">The field label used when the number is missing, malformed text or longer than <see cref="AdminDomainLimits.MaxDefaultLength"/>.</param>
    /// <param name="invalid">Creates the error for input that is not a phone number.</param>
    /// <returns>The phone number, or <see langword="null"/> when an error was added.</returns>
    public static PhoneNumber? Create(ValidationErrors errors, string? value, string label, Func<Result> invalid)
    {
        var sanitized = SanitizedText.Required(errors, value, "Mobile", label, AdminDomainLimits.MaxDefaultLength);
        if (sanitized is null)
        {
            return null;
        }

        var phoneNumber = PhoneNumber.Create(sanitized);
        if (phoneNumber.IsFailure)
        {
            errors.Add(invalid());
            return null;
        }

        return phoneNumber.Value;
    }
}
