namespace ViajantesTurismo.Testing;

/// <summary>Sends edits that name the version they are based on.</summary>
public static class ConditionalRequests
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
    public static async Task<HttpResponseMessage> PutIfMatch<T>(this HttpClient client, Uri uri, T body, string? ifMatch, CancellationToken ct) =>
        await Send(client, HttpMethod.Put, uri, body, ifMatch, ct);

    /// <summary>Sends a JSON <c>POST</c> with the given <c>If-Match</c>.</summary>
    /// <param name="client">The API client.</param>
    /// <param name="uri">The address of the action on the record.</param>
    /// <param name="body">The request of the action.</param>
    /// <param name="ifMatch">The raw header value, or null to leave it out.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <typeparam name="T">The request contract.</typeparam>
    public static async Task<HttpResponseMessage> PostIfMatch<T>(this HttpClient client, Uri uri, T body, string? ifMatch, CancellationToken ct) =>
        await Send(client, HttpMethod.Post, uri, body, ifMatch, ct);

    private static async Task<HttpResponseMessage> Send<T>(
        HttpClient client, HttpMethod method, Uri uri, T body, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var request = new HttpRequestMessage(method, uri) { Content = JsonContent.Create(body) };
        if (ifMatch is not null && !request.Headers.TryAddWithoutValidation("If-Match", ifMatch))
        {
            throw new ArgumentException("The header value cannot be sent.", nameof(ifMatch));
        }

        return await client.SendAsync(request, ct);
    }
}
