using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

/// <summary>Named starting states for payment-account tests; none of them asserts the behavior under test.</summary>
internal static class PaymentAccountStartingStates
{
    /// <summary>A draft account paying a euro IBAN, created by <paramref name="creator"/>.</summary>
    public static PaymentAccount DraftIbanAccount(string creator, DateTimeOffset now, string label = "EUR account")
    {
        var recipient = PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value;
        return PaymentAccount.Create(Guid.CreateVersion7(), label, recipient, creator, now).Value;
    }

    /// <summary>A draft account paying an e-mail Pix key, created by <paramref name="creator"/>.</summary>
    public static PaymentAccount DraftPixAccount(string creator, DateTimeOffset now)
    {
        var recipient = PaymentRecipientDetails.CreatePix("Recipient", PixKeyType.Email, "payments@example.com").Value;
        return PaymentAccount.Create(Guid.CreateVersion7(), "Pix account", recipient, creator, now).Value;
    }

    /// <summary>A euro IBAN account its creator verified as the sole administrator by bank statement.</summary>
    public static PaymentAccount VerifiedIbanAccount(string creator, DateTimeOffset now, string label = "EUR account")
    {
        var account = DraftIbanAccount(creator, now, label);
        var verified = account.Verify(account.Version, creator, now, PaymentAccountVerificationMethod.BankStatement, now, true, true, TestStaffing.SoleAdmin);
        return verified.IsSuccess ? account : throw new InvalidOperationException("The starting account could not be verified.");
    }
}
