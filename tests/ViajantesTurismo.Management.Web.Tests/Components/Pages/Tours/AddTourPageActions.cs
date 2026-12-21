using Add = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>What staff do on the new tour page.</summary>
internal static class AddTourPageActions
{
    /// <summary>Types the values into the form, a valid tour unless given.</summary>
    public static async Task FillForm(this IRenderedComponent<Add> cut, TourFormValues? values = null)
    {
        values ??= new TourFormValues();
        await cut.InvokeAsync(() => cut.Find("input#identifier").Change(values.Identifier));
        await cut.InvokeAsync(() => cut.Find("input#name").Change(values.Name));
        await cut.InvokeAsync(() => cut.Find("input#price").Change(values.Price));
        await cut.InvokeAsync(() => cut.Find("input#singleRoom").Change(values.SingleRoomSupplement));
        await cut.InvokeAsync(() => cut.Find("input#regularBike").Change(values.RegularBikePrice));
        await cut.InvokeAsync(() => cut.Find("input#eBike").Change(values.EBikePrice));
        await cut.InvokeAsync(() => cut.Find("textarea#services").Change(values.Services));
        await cut.InvokeAsync(() => cut.Find("input#minCustomers").Change(values.MinCustomers));
        await cut.InvokeAsync(() => cut.Find("input#maxCustomers").Change(values.MaxCustomers));
    }

    /// <summary>Submits the form without waiting for the save to finish.</summary>
    public static async Task SubmitForm(this IRenderedComponent<Add> cut) =>
        await cut.InvokeAsync(() => cut.Find("form").Submit());
}
