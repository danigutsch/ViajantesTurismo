namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Named starting states of the pages that are given a new address.</summary>
internal static class ReusedPageStartingStates
{
    /// <summary>Adds two bookings told apart by their notes.</summary>
    public static (GetBookingDto First, GetBookingDto Second) AddTwoNotedBookings(this FakeBookingsApiClient bookings)
    {
        var first = BuildBookingDto(notes: "First booking notes");
        var second = BuildBookingDto(notes: "Second booking notes");
        bookings.AddBooking(first);
        bookings.AddBooking(second);
        return (first, second);
    }

    /// <summary>Lists <paramref name="altText" /> as the only photo of the catalog.</summary>
    public static void HasOnlyPhoto(this Catalog.FakeCatalogToursApiClient catalog, string altText, bool requiresHumanReview = false) =>
        catalog.Images = [new CatalogMediaImageDto { Id = Guid.CreateVersion7(), AltText = altText, RequiresHumanReview = requiresHumanReview, ResponsiveVariants = [] }];
}
