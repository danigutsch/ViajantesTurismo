using ViajantesTurismo.Admin.Domain.PaymentAccounts;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Rewrites a stored payment account into each <see cref="PaymentAccountTamper" /> shape.</summary>
internal static class PaymentAccountTampering
{
    /// <summary>Rewrites the account under its own protection key.</summary>
    public static async Task Apply(PaymentTestSession session, Guid accountId, PaymentAccountTamper tamper, CancellationToken ct) =>
        await session.RewriteAccount(
            accountId,
            state => tamper switch
            {
                PaymentAccountTamper.InvalidState => state with { Label = " " },
                PaymentAccountTamper.OtherAccount => state with { Id = Guid.CreateVersion7() },
                _ => state,
            },
            tamper switch
            {
                PaymentAccountTamper.RowAtOtherVersion => row => row.Version++,
                PaymentAccountTamper.RowAtOtherRevision => row => row.Revision++,
                PaymentAccountTamper.RowWithOtherStatus => row => row.Status = PaymentAccountStatus.Verified,
                _ => null,
            },
            ct);
}
