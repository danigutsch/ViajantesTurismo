using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

/// <summary>Helpers for the mediator dispatch endpoint tests.</summary>
internal static class AdminMediatorDispatchEndpointTestsHelpers
{
    /// <summary>Creates the booking mutation request for the method and action, with a valid body where the endpoint needs one.</summary>
    public static HttpRequestMessage CreateBookingRequest(string method, Guid bookingId, string action)
    {
        var path = action.Length == 0 ? $"/api/v1/bookings/{bookingId}" : $"/api/v1/bookings/{bookingId}/{action}";
        return new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative))
        {
            Content = action switch
            {
                "discount" => JsonContent.Create(DtoBuilders.BuildUpdateBookingDiscountDto()),
                "details" => JsonContent.Create(DtoBuilders.BuildUpdateBookingDetailsDto()),
                "notes" => JsonContent.Create(DtoBuilders.BuildUpdateBookingNotesDto()),
                _ => null
            }
        };
    }
}
