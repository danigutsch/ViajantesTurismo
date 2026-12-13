namespace ViajantesTurismo.Admin.Domain.PaymentAccounts;

/// <summary>Persistence snapshot of a US bank account.</summary>
/// <remarks>Untrusted persistence data. Restore through <see cref="UsBankAccount" /> before use.</remarks>
/// <param name="AccountNumber">The account number.</param>
/// <param name="AccountType">The account type.</param>
/// <param name="AchRoutingNumber">The routing number for ACH transfers, or null when the account receives none.</param>
/// <param name="WireRoutingNumber">The routing number for domestic wire transfers, or null when the account receives none.</param>
/// <param name="Bic">The BIC for transfers from outside the United States, or null when the bank has none.</param>
/// <param name="BankName">The name of the bank.</param>
/// <param name="BankAddress">The address of the bank.</param>
/// <param name="RecipientAddress">The address of the account holder.</param>
public sealed record UsBankAccountState(
    string? AccountNumber, UsAccountType AccountType, string? AchRoutingNumber, string? WireRoutingNumber, string? Bic,
    string? BankName, PaymentAddressState? BankAddress, PaymentAddressState? RecipientAddress)
{
    /// <inheritdoc />
    public override string ToString() => "UsBankAccountState [redacted]";
}
