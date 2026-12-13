using CustomerDetails = ViajantesTurismo.Management.Web.Components.Pages.Customers.Details;
using TourDetails = ViajantesTurismo.Management.Web.Components.Pages.Tours.Details;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Opens the create-booking forms and fills them with a valid booking.</summary>
internal static class BookingRepeatedCreateActions
{
    /// <summary>Opens the form of a tour for one customer.</summary>
    public static async Task<IRenderedComponent<BookingCreateForm>> OpenTourForm(IRenderedComponent<TourDetails> cut, Guid customerId)
    {
        await cut.WaitForElement("button:contains('Add Booking')").ClickAsync();
        var form = cut.FindComponent<BookingCreateForm>();
        form.Instance.Model.CustomerId = customerId;
        form.Instance.Model.PrincipalBikeType = BikeTypeDto.Regular;
        return form;
    }

    /// <summary>Opens the form of a customer for one tour.</summary>
    public static async Task<IRenderedComponent<CustomerBookingCreateForm>> OpenCustomerForm(IRenderedComponent<CustomerDetails> cut, Guid tourId)
    {
        await cut.WaitForElement("button:contains('Add Booking')").ClickAsync();
        var form = cut.FindComponent<CustomerBookingCreateForm>();
        await form.Find("#tourId").ChangeAsync(tourId.ToString());
        form.Instance.Model.PrincipalBikeType = BikeTypeDto.Regular;
        return form;
    }
}
