using System.Net;
using SharedKernel.HttpClients;
using CustomerDetails = ViajantesTurismo.Management.Web.Components.Pages.Customers.Details;
using TourDetails = ViajantesTurismo.Management.Web.Components.Pages.Tours.Details;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Opens the create-booking forms and fills them with a valid booking.</summary>
internal static class BookingRepeatedCreateActions
{
    /// <summary>The API answer when the reply to a create is lost.</summary>
    private static readonly HttpOutcome ReplyLost = HttpOutcomeMapper.Status(HttpOutcomeKind.TransportFailure, HttpStatusCode.ServiceUnavailable);

    private static readonly HttpOutcome AlreadyExists = new()
    {
        Kind = HttpOutcomeKind.Conflict,
        StatusCode = HttpStatusCode.Conflict,
        Location = new Uri("/api/v1/bookings/existing", UriKind.Relative)
    };

    /// <summary>Sends the form once with its reply lost; every later send is answered as already existing.</summary>
    public static async Task LoseReply<TForm>(IRenderedComponent<TForm> form, FakeBookingsApiClient bookings)
        where TForm : Microsoft.AspNetCore.Components.IComponent
    {
        bookings.SetCreateBookingOutcome(ReplyLost);
        await form.Find("form").SubmitAsync();
        bookings.SetCreateBookingOutcome(AlreadyExists);
    }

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
