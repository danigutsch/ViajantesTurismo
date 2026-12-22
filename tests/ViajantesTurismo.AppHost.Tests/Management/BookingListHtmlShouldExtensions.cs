using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.AppHost.Tests.Management;

/// <summary>Assertions on the booking links of a prerendered Management page.</summary>
internal static class BookingListHtmlShouldExtensions
{
    /// <summary>Asserts that <paramref name="html" /> links the first page of <paramref name="expected" /> and nothing after it.</summary>
    /// <param name="html">The prerendered page.</param>
    /// <param name="expected">The bookings in display order.</param>
    /// <param name="size">The number of bookings on one page.</param>
    public static void ShouldLinkOnlyTheFirstPageOfBookings(this string html, IReadOnlyList<Booking> expected, int size)
    {
        html.ShouldContain($"/bookings/{expected[0].Id}", StringComparison.Ordinal);
        html.ShouldContain($"/bookings/{expected[size - 1].Id}", StringComparison.Ordinal);
        html.ShouldNotContain($"/bookings/{expected[size].Id}", StringComparison.Ordinal);
    }
}
