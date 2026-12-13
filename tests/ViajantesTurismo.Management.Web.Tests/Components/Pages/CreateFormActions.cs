using Add = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Fills and submits the forms that create a record.</summary>
internal static class CreateFormActions
{
    /// <summary>Fills the tour form with a valid tour and submits it.</summary>
    public static async Task SubmitTour(IRenderedComponent<Add> page)
    {
        await page.Find("input#identifier").ChangeAsync("CUBA2024");
        await page.Find("input#name").ChangeAsync("Cuba Adventure");
        await page.Find("input#price").ChangeAsync("1500");
        await page.Find("input#singleRoom").ChangeAsync("200");
        await page.Find("input#regularBike").ChangeAsync("50");
        await page.Find("input#eBike").ChangeAsync("100");
        await page.Find("textarea#services").ChangeAsync("Hotel");
        await page.Find("input#minCustomers").ChangeAsync("5");
        await page.Find("input#maxCustomers").ChangeAsync("15");
        await page.Find("form").SubmitAsync();
    }
}
