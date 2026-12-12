using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>
/// Sends each payment-account command with a representative request for the client tests.
/// </summary>
internal static class PaymentAccountsApiClientTestsHelpers
{
    /// <summary>The account every command other than creation targets.</summary>
    public static readonly Guid AccountId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>Sends the named command with expected version 3 and the given idempotency key.</summary>
    public static async Task<HttpOutcome<GetPaymentAccountDto>> Send(
        PaymentAccountsApiClient sut, string command, string key, CancellationToken ct)
    {
        var recipient = new PaymentRecipientDto
        {
            SettlementCurrency = "EUR",
            Kind = PaymentAccountKindDto.Iban,
            RecipientName = "Viajantes Turismo",
            Iban = "DE00123456781234",
            Bic = "DEUTDEFF",
        };
        return command switch
        {
            "Create" => await sut.Create(new CreatePaymentAccountDto { Label = "Main euro account", Recipient = recipient }, key, ct),
            "Update" => await sut.Update(
                AccountId, new UpdatePaymentAccountDto { ExpectedVersion = 3, Label = "Main euro account", Recipient = recipient }, key, ct),
            "Verify" => await sut.Verify(AccountId, new VerifyPaymentAccountDto
            {
                ExpectedVersion = 3,
                Method = PaymentAccountVerificationMethodDto.BankConfirmation,
                CheckedAt = new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero),
                IndependentCheckAttested = true,
                Confirmed = true,
            }, key, ct),
            "Review" => await sut.Review(
                AccountId, new ReviewPaymentAccountDto { ExpectedVersion = 3, Outcome = PaymentAccountReviewOutcomeDto.Approved }, key, ct),
            "Retire" => await sut.Retire(
                AccountId, new RetirePaymentAccountDto { ExpectedVersion = 3, Reason = PaymentAccountReasonDto.NoLongerUsed, Confirmed = true }, key, ct),
            "WithdrawVerification" => await sut.WithdrawVerification(
                AccountId, new WithdrawPaymentAccountVerificationDto { ExpectedVersion = 3, Confirmed = true }, key, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
        };
    }
}
