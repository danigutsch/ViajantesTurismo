using SharedKernel.InputNormalization;

namespace ViajantesTurismo.Admin.Domain.PaymentAccounts;

/// <summary>
/// The rule for names and labels that people write. Unlike an identifier they may hold format characters, such as the joiners that
/// Persian and Indic scripts need.
/// </summary>
internal static class HumanText
{
    /// <summary>Returns whether the text is within the limit and already in its sanitized form, so it is stored as entered.</summary>
    /// <param name="value">The entered or stored text.</param>
    /// <param name="maxLength">The longest text allowed.</param>
    public static bool IsClean(string? value, int maxLength) =>
        value is not null
        && value.Length <= maxLength
        && StringSanitizer.TrySanitize(value, out var sanitized)
        && sanitized is { Length: > 0 }
        && !value.Any(char.IsControl)
        && string.Equals(sanitized, value.Normalize(), StringComparison.Ordinal);
}
