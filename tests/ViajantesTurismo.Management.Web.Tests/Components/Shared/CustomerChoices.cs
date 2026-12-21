using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

/// <summary>Named starting states of the customer search.</summary>
internal static class CustomerChoices
{
    /// <summary>A customer who can be chosen.</summary>
    public static GetCustomerOptionDto ChosenRider(string? email = "chosen@example.test") =>
        new(Guid.NewGuid(), "Chosen", "Rider", email, BikeTypeDto.Regular);

    /// <summary>Makes every search answer only <paramref name="choice" />.</summary>
    public static void OffersOnly(this FakeCustomersApiClient customers, GetCustomerOptionDto choice) =>
        customers.SetSearchCustomerOptionsHandler((_, _) => Task.FromResult(
            HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new GetCustomerOptionsDto([choice], 1))));
}
