using Microsoft.AspNetCore.Components.QuickGrid;
using Index = ViajantesTurismo.Management.Web.Components.Pages.Bookings.Index;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Actions on the bookings index page.</summary>
internal static class BookingsIndexActions
{
    /// <summary>Sorts the bookings grid by its Tour column in the given direction.</summary>
    public static async Task SortByTour(this IRenderedComponent<Index> cut, SortDirection direction)
    {
        var grid = cut.FindComponent<QuickGrid<GetBookingDto>>().Instance;
        var column = cut.FindComponents<TemplateColumn<GetBookingDto>>()
            .ShouldHaveSingleItem(candidate => candidate.Instance.Title == "Tour").Instance;
        await cut.InvokeAsync(() => grid.SortByColumnAsync(column, direction));
    }
}
