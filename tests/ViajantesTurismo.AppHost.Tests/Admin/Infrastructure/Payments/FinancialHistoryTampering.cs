namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Rewrites a stored booking financial history into each <see cref="FinancialHistoryTamper" /> shape.</summary>
internal static class FinancialHistoryTampering
{
    /// <summary>Rewrites the history under its own protection key.</summary>
    public static async Task Apply(PaymentTestSession session, Guid bookingId, FinancialHistoryTamper tamper, CancellationToken ct) =>
        await session.RewriteFinancialHistory(
            bookingId,
            state => tamper switch
            {
                FinancialHistoryTamper.InvalidState => state with { SchemaVersion = 0 },
                FinancialHistoryTamper.OtherBooking => state with { BookingId = Guid.CreateVersion7() },
                _ => state,
            },
            tamper == FinancialHistoryTamper.RowAtOtherVersion ? row => row.Version++ : null,
            ct);
}
