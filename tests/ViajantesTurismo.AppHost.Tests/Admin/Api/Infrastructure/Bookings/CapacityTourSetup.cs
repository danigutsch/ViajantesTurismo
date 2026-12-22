using System.Net;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Integration.Helpers;

namespace ViajantesTurismo.AppHost.Tests.Admin.Api.Infrastructure.Bookings;

/// <summary>Arranges tours with a given capacity for the booking capacity tests.</summary>
internal static class CapacityTourSetup
{
    /// <summary>Starting state: a new tour that takes between <paramref name="minCustomers"/> and <paramref name="maxCustomers"/> customers, read back from the API.</summary>
    public static async Task<GetTourDto> CreateTour(HttpClient client, int minCustomers, int maxCustomers, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(client);

        var request = DtoBuilders.BuildCreateTourDto(minCustomers: minCustomers, maxCustomers: maxCustomers);
        using var createResponse = await client.CreateTour(request, ct);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var location = createResponse.Headers.Location.ShouldNotBeNull();
        using var getResponse = await client.GetAsync(location, ct);
        var tour = await getResponse.Content.ReadFromJsonAsync<GetTourDto>(ct);
        return tour.ShouldNotBeNull();
    }
}
