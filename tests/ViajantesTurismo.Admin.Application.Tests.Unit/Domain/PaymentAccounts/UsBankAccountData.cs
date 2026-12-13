using ViajantesTurismo.Admin.Domain.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.PaymentAccounts;

/// <summary>Provides a complete US bank account whose ACH and wire routing numbers differ.</summary>
internal static class UsBankAccountData
{
    /// <summary>The address of the bank.</summary>
    public static PaymentAddressState BankAddress => new("270 Park Avenue", "New York", "NY", "10017", "US");

    /// <summary>The address of an account holder outside the United States.</summary>
    public static PaymentAddressState RecipientAddress => new("Rua Augusta 100", "Lisboa", null, "1100-053", "PT");

    /// <summary>A checking account that receives ACH, domestic wire and international wire transfers.</summary>
    public static UsBankAccountState Account => new(
        "000123456789", UsAccountType.Checking, "021000021", "026009593", "CHASUS33", "Example Bank", BankAddress, RecipientAddress);
}
