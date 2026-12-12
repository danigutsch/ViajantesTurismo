using Microsoft.Net.Http.Headers;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Preconditions;

/// <summary>Sends edits that name the version they are based on.</summary>
internal static class ConditionalRequests
{
    /// <summary>The entity tag of a record that nobody changed since its creation.</summary>
    public const string FirstVersion = "\"1\"";

    /// <summary>Sends a JSON <c>PUT</c> with the given <c>If-Match</c>.</summary>
    /// <param name="client">The API client.</param>
    /// <param name="uri">The address of the record.</param>
    /// <param name="body">The new details.</param>
    /// <param name="ifMatch">The raw header value, or null to leave it out.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <typeparam name="T">The request contract.</typeparam>
    public static async Task<HttpResponseMessage> PutIfMatch<T>(this HttpClient client, Uri uri, T body, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var request = new HttpRequestMessage(HttpMethod.Put, uri) { Content = JsonContent.Create(body) };
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation(HeaderNames.IfMatch, ifMatch).ShouldBeTrue();
        }

        return await client.SendAsync(request, ct);
    }
}
