namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>Builds payment account details for form model tests.</summary>
internal static class PaymentAccountFormModelData
{
    /// <summary>Wraps a recipient in a draft account labelled "Operating account".</summary>
    public static GetPaymentAccountDetailsDto Details(PaymentRecipientDto recipient) => new()
    {
        Account = new GetPaymentAccountDto
        {
            SettlementCurrency = recipient.SettlementCurrency,
            Id = Guid.CreateVersion7(),
            Version = 1,
            Label = "Operating account",
            Status = PaymentAccountStatusDto.Draft,
            Kind = recipient.Kind,
            RevisionId = Guid.CreateVersion7(),
            Revision = 1,
            MaskedIdentifier = "****",
            CreatedBy = "sole-admin",
            CreatedAt = DateTimeOffset.UnixEpoch,
            VerificationMethod = default,
            SelfApproved = false,
            ReviewOutcome = default,
            RequiresAttention = false
        },
        Recipient = recipient
    };
}
