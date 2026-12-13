namespace ViajantesTurismo.Admin.Domain.PaymentAccounts;

/// <summary>Persistence snapshot of a structured postal address that a bank transfer names.</summary>
/// <remarks>Untrusted persistence data. Restore through <see cref="UsBankAccount" /> before use.</remarks>
/// <param name="Street">The street and number.</param>
/// <param name="City">The city.</param>
/// <param name="State">The state or region; required in the United States.</param>
/// <param name="PostalCode">The postal code.</param>
/// <param name="Country">The ISO 3166-1 alpha-2 country code.</param>
public sealed record PaymentAddressState(string? Street, string? City, string? State, string? PostalCode, string? Country)
{
    /// <inheritdoc />
    public override string ToString() => "PaymentAddressState [redacted]";
}
