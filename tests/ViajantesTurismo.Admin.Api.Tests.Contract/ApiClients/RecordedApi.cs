using System.Net;
using SharedKernel.Testing.Contracts;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>An API that answers every request and remembers each request it received.</summary>
internal sealed class RecordedApi : IDisposable
{
    private readonly List<RecordedRequest> requests = [];

    private RecordedApi(Func<RecordedRequest, HttpResponseMessage> reply) =>
        Client = ContractHttpClientTestHelper.CreateClient(async (message, ct) =>
        {
            var recorded = new RecordedRequest(
                message.Method.Method,
                message.RequestUri?.PathAndQuery ?? string.Empty,
                message.Content is null ? null : await message.Content.ReadAsStringAsync(ct),
                message.Content?.Headers.ContentType?.ToString(),
                message.Headers.ToDictionary(
                    header => header.Key, header => header.Value.ToArray(), StringComparer.OrdinalIgnoreCase));
            requests.Add(recorded);
            return reply(recorded);
        });

    /// <summary>The client that talks to this API.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Every request received, in the order it arrived.</summary>
    public IReadOnlyList<RecordedRequest> Requests => requests;

    /// <summary>The method and path of the last request, or empty before any request.</summary>
    public string Request => requests.Count == 0 ? string.Empty : requests[^1].Line;

    /// <summary>The path and query of the last request, or empty before any request.</summary>
    public string Path => requests.Count == 0 ? string.Empty : requests[^1].PathAndQuery;

    /// <summary>The body of the last request, or <see langword="null" /> when it had none.</summary>
    public string? Body => requests.Count == 0 ? null : requests[^1].Body;

    /// <summary>Gives the values the last request sent for one header.</summary>
    /// <param name="name">The header name.</param>
    /// <returns>The values, or none when the request did not send the header.</returns>
    public IReadOnlyList<string> HeaderValues(string name) => requests.Count == 0 ? [] : requests[^1].HeaderValues(name);

    /// <summary>Starts an API that answers every request with a JSON body.</summary>
    /// <param name="json">The response body.</param>
    /// <param name="status">The response status.</param>
    /// <returns>The API.</returns>
    public static RecordedApi Replying(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(_ => ContractHttpClientTestHelper.JsonResponse(json, status));

    /// <summary>Starts an API that answers every request with a status and no body.</summary>
    /// <param name="status">The response status.</param>
    /// <returns>The API.</returns>
    public static RecordedApi Replying(HttpStatusCode status) => new(_ => new HttpResponseMessage(status));

    /// <summary>Starts an API that answers every request with a new response from <paramref name="reply" />.</summary>
    /// <param name="reply">Builds the response.</param>
    /// <returns>The API.</returns>
    public static RecordedApi ReplyingWith(Func<HttpResponseMessage> reply) => new(_ => reply());

    /// <summary>Starts an API that chooses its response from the request.</summary>
    /// <param name="reply">Builds the response for the request.</param>
    /// <returns>The API.</returns>
    public static RecordedApi ReplyingTo(Func<RecordedRequest, HttpResponseMessage> reply) => new(reply);

    /// <summary>Starts an API that answers every request with 201 Created and a location.</summary>
    /// <param name="location">The location header.</param>
    /// <returns>The API.</returns>
    public static RecordedApi Creating(Uri location) =>
        new(_ => new HttpResponseMessage(HttpStatusCode.Created) { Headers = { Location = location } });

    /// <inheritdoc />
    public void Dispose() => Client.Dispose();
}
