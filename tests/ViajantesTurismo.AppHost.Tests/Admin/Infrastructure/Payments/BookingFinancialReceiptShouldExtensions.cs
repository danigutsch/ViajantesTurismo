using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Assertions on the receipts that a booking financial read returned, against the receipts that were seeded.</summary>
internal static class BookingFinancialReceiptShouldExtensions
{
    /// <summary>Asserts that the receipts are the seeded ones in the same order, and that each reference is masked to its last four characters.</summary>
    public static void ShouldBeMaskedReceiptsOf(this IReadOnlyList<GetBookingReceiptDto> receipts, IReadOnlyList<(Guid Id, string Reference)> seeded)
    {
        receipts.Select(receipt => receipt.Id).ShouldBe(seeded.Select(receipt => receipt.Id));
        receipts.Select(receipt => receipt.Reference).ShouldBe(seeded.Select(receipt => "…" + receipt.Reference[^4..]));
    }

    /// <summary>Asserts that the receipts show the seeded references in full and in the same order.</summary>
    public static void ShouldRevealReferencesOf(this IReadOnlyList<GetBookingReceiptDto> receipts, IReadOnlyList<(Guid Id, string Reference)> seeded) =>
        receipts.Select(receipt => receipt.Reference).ShouldBe(seeded.Select(receipt => receipt.Reference));
}
