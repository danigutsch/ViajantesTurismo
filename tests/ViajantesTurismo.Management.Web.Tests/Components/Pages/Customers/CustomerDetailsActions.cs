using ViajantesTurismo.Management.Web.Components.Pages.Customers;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

/// <summary>Uses the new booking form of the customer details page.</summary>
internal static class CustomerDetailsActions
{
    /// <summary>Opens the new booking form and chooses a tour and a regular bike.</summary>
    public static async Task<IRenderedComponent<CustomerBookingCreateForm>> FillBookingForm(this IRenderedComponent<Details> cut, Guid tourId)
    {
        await cut.InvokeAsync(() => cut.Find("button:contains('Add Booking')").Click());
        await cut.WaitForAssertionAsync(() => cut.FindComponent<CustomerBookingCreateForm>());

        var form = cut.FindComponent<CustomerBookingCreateForm>();
        await cut.InvokeAsync(() => form.Find("#tourId").Change(tourId));
        form.Instance.Model.PrincipalBikeType = BikeTypeDto.Regular;
        return form;
    }

    /// <summary>Fills the new booking form for a tour and submits it.</summary>
    public static async Task SubmitNewBooking(this IRenderedComponent<Details> cut, Guid tourId)
    {
        var form = await cut.FillBookingForm(tourId);
        await cut.InvokeAsync(() => form.Find("form").Submit());
    }
}
