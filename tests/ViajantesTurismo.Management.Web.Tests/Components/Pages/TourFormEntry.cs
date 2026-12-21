using Add = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Types a valid tour into the new tour form without submitting it.</summary>
internal static class TourFormEntry
{
    /// <summary>Types the identifier and name.</summary>
    public static async Task EnterTourNames(this IRenderedComponent<Add> page)
    {
        await page.InvokeAsync(() => page.Find("input#identifier").Change("CUBA2024"));
        await page.InvokeAsync(() => page.Find("input#name").Change("Cuba Adventure"));
    }

    /// <summary>Types the prices, the included services and the group size.</summary>
    public static async Task EnterTourTerms(this IRenderedComponent<Add> page)
    {
        await page.InvokeAsync(() => page.Find("input#price").Change("1500"));
        await page.InvokeAsync(() => page.Find("input#singleRoom").Change("200"));
        await page.InvokeAsync(() => page.Find("input#regularBike").Change("50"));
        await page.InvokeAsync(() => page.Find("input#eBike").Change("100"));
        await page.InvokeAsync(() => page.Find("textarea#services").Change("Hotel\nBreakfast\nLunch"));
        await page.InvokeAsync(() => page.Find("input#minCustomers").Change("5"));
        await page.InvokeAsync(() => page.Find("input#maxCustomers").Change("15"));
    }
}
