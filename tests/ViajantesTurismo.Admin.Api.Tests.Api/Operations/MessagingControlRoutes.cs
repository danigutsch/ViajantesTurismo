using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Operations;

/// <summary>Names the messaging control routes and posts a control to each of them.</summary>
internal static class MessagingControlRoutes
{
    /// <summary>The route prefix of the messaging operations.</summary>
    internal const string Messaging = "/api/v1/operations/messaging";

    /// <summary>The identifier of the event every control names.</summary>
    internal const string EventId = "0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091";

    /// <summary>Gets every route that dispatches a messaging control.</summary>
    internal static IReadOnlyList<string> All
    {
        get;
    } =
    [
        $"{Messaging}/outbox/{EventId}/body",
        $"{Messaging}/catalog-delivery/{EventId}/body",
        $"{Messaging}/catalog-delivery/{EventId}/requeue",
        $"{Messaging}/events/{EventId}/export",
    ];

    /// <summary>Posts the control to every route and records the status and whether the response disabled storage.</summary>
    internal static async Task<IReadOnlyList<(HttpStatusCode Status, bool NoStore)>> PostToEach(
        this HttpClient client, CreateMessagingControlDto control, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(client);

        List<(HttpStatusCode Status, bool NoStore)> responses = [];
        foreach (var route in All)
        {
            using var response = await client.PostAsJsonAsync(new Uri(route, UriKind.Relative), control, ct);
            responses.Add((response.StatusCode, response.Headers.CacheControl?.NoStore == true));
        }

        return responses;
    }
}
