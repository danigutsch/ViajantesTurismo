using System.Text;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Sends one request to every document route and records what each route answered.</summary>
internal static class DocumentRouteSweep
{
    /// <summary>Sends a request to each route in <see cref="DocumentEndpointRouteCase.All" />, shaped by <paramref name="decorate" />.</summary>
    /// <param name="client">The client that sends the requests.</param>
    /// <param name="decorate">Adds headers and content to a request, given its route pattern.</param>
    /// <param name="ct">The cancellation token.</param>
    public static async Task<IReadOnlyList<DocumentRouteOutcome>> Send(
        HttpClient client, Action<HttpRequestMessage, string> decorate, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(decorate);

        var outcomes = new List<DocumentRouteOutcome>();
        foreach (var (method, pattern, requestPath) in DocumentEndpointRouteCase.All)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(requestPath, UriKind.Relative));
            decorate(request, pattern);
            using var response = await client.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            outcomes.Add(new DocumentRouteOutcome(method, pattern, response.StatusCode, DocumentNoStoreHeaders.ArePresent(response), body));
        }

        return outcomes;
    }

    /// <summary>
    /// Adds the inputs a route needs to be refused or not found rather than rejected as malformed: an invalid operation key for
    /// the generating routes, a fresh one for regeneration, a field value for a PATCH and an empty body for placing a hold.
    /// </summary>
    public static Action<HttpRequestMessage, string> WithRouteInputs() =>
        (request, pattern) =>
        {
            if (pattern.Contains("bookings/{bookingId:guid}", StringComparison.Ordinal) || pattern.Contains("tours/{tourId:guid}", StringComparison.Ordinal))
            {
                request.Headers.TryAddWithoutValidation("Idempotency-Key", "invalid key");
            }
            else if (pattern.EndsWith("/regenerate", StringComparison.Ordinal))
            {
                request.Headers.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
            }

            if (request.Method == HttpMethod.Patch)
            {
                request.Content = new StringContent("{\"value\":\"Updated\"}", Encoding.UTF8, "application/json");
            }

            if (pattern.Contains("/holds", StringComparison.Ordinal) && request.Method == HttpMethod.Post)
            {
                request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            }
        };

    /// <summary>Adds a fresh operation key to every request and the marker as the content of every request that is not a GET.</summary>
    public static Action<HttpRequestMessage, string> WithOperationKeyAndMarkedBody(string marker) =>
        (request, _) =>
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
            if (request.Method != HttpMethod.Get)
            {
                request.Content = new StringContent($$"""{"value":"{{marker}}"}""", Encoding.UTF8, "application/json");
            }
        };

    /// <summary>Adds an invalid operation key to every request.</summary>
    public static Action<HttpRequestMessage, string> WithInvalidOperationKey() =>
        (request, _) => request.Headers.TryAddWithoutValidation("Idempotency-Key", "invalid key");

    /// <summary>Adds the token marker as a header, and the body marker as the content of a PATCH.</summary>
    public static Action<HttpRequestMessage, string> WithMarkers(string tokenMarker, string bodyMarker) =>
        (request, _) =>
        {
            request.Headers.TryAddWithoutValidation("X-Synthetic-Authorization-Marker", tokenMarker);
            if (request.Method == HttpMethod.Patch)
            {
                request.Content = new StringContent($$"""{"value":"{{bodyMarker}}"}""", Encoding.UTF8, "application/json");
            }
        };
}
