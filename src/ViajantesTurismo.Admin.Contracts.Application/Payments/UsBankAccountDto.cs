using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Contains the sensitive details of a US bank account; never include them in telemetry.</summary>
/// <remarks>Give at least one routing number. Banks may use different ones for ACH and for wire transfers.</remarks>
public sealed record UsBankAccountDto
{
    /// <summary>Gets the account number: digits or capital letters without spaces or hyphens.</summary>
    [StringLength(17)]
    public required string AccountNumber
    {
        get; init;
    }
    /// <summary>Gets the account type.</summary>
    public required UsAccountTypeDto AccountType
    {
        get; init;
    }
    /// <summary>Gets the nine-digit routing number for ACH transfers, or null when the account receives none.</summary>
    [StringLength(9)]
    public string? AchRoutingNumber
    {
        get; init;
    }
    /// <summary>Gets the nine-digit routing number for domestic wire transfers, or null when the account receives none.</summary>
    [StringLength(9)]
    public string? WireRoutingNumber
    {
        get; init;
    }
    /// <summary>Gets the BIC for transfers from outside the United States, or null when the bank has none.</summary>
    [StringLength(11)]
    public string? Bic
    {
        get; init;
    }
    /// <summary>Gets the name of the bank.</summary>
    [StringLength(ContractConstants.MaxNameLength)]
    public required string BankName
    {
        get; init;
    }
    /// <summary>Gets the address of the bank.</summary>
    public required PaymentAddressDto BankAddress
    {
        get; init;
    }
    /// <summary>Gets the address of the account holder.</summary>
    public required PaymentAddressDto RecipientAddress
    {
        get; init;
    }
    /// <inheritdoc />
    public override string ToString() => "UsBankAccountDto [redacted]";
}
