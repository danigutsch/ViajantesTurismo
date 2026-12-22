using Details = ViajantesTurismo.Management.Web.Components.Pages.Tours.Details;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>Books a customer from the tour details page.</summary>
internal static class TourBookingFormActions
{
    /// <summary>Waits for the "Add Booking" button and clicks it.</summary>
    public static async Task OpenBookingForm(this IRenderedComponent<Details> cut)
    {
        await cut.WaitForAssertionAsync(() => cut.Find("button:contains('Add Booking')"));
        await cut.InvokeAsync(() => cut.Find("button:contains('Add Booking')").Click());
        await cut.WaitForAssertionAsync(() => cut.FindComponent<BookingCreateForm>());
    }

    /// <summary>Chooses the customer with a regular bike in the open booking form and submits it.</summary>
    public static async Task SubmitBooking(this IRenderedComponent<Details> cut, GetCustomerDto customer)
    {
        var form = cut.FindComponent<BookingCreateForm>();
        form.Instance.Model.CustomerId = customer.Id;
        form.Instance.Model.PrincipalBikeType = BikeTypeDto.Regular;
        await cut.InvokeAsync(() => form.Find("form").Submit());
    }
}
