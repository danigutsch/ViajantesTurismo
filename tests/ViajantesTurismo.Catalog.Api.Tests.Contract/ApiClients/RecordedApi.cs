using System.Net;
using SharedKernel.Testing.Contracts;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>An API that gives every request the same reply and remembers what it was asked.</summary>
internal sealed class RecordedApi : IDisposable
{
    private readonly List<string> requests = [];

    private RecordedApi(Func<HttpResponseMessage> reply) =>
        Client = ContractHttpClientTestHelper.CreateClient(message =>
        {
            Path = message.RequestUri?.PathAndQuery ?? string.Empty;
            Request = $"{message.Method} {Path}";
            requests.Add(Request);
            HasContent = message.Content is not null;
            Body = message.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty;
            MediaType = message.Content?.Headers.ContentType?.MediaType ?? string.Empty;
            IfMatch = message.Headers.IfMatch.Count == 0 ? null : message.Headers.IfMatch.ToString();
            return reply();
        });

    /// <summary>Gets the HTTP client that reaches this API.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Gets the method and path of the last request, or nothing before the first one.</summary>
    public string Request
    {
        get; private set;
    } = string.Empty;

    /// <summary>Gets the path and query of the last request, or nothing before the first one.</summary>
    public string Path
    {
        get; private set;
    } = string.Empty;

    /// <summary>Gets the method and path of every request, in the order they arrived.</summary>
    public IReadOnlyList<string> Requests => requests;

    /// <summary>Gets whether the last request carried content.</summary>
    public bool HasContent
    {
        get; private set;
    }

    /// <summary>Gets the content of the last request as text, or nothing when it had none.</summary>
    public string Body
    {
        get; private set;
    } = string.Empty;

    /// <summary>Gets the media type of the last request's content, or nothing when it had none.</summary>
    public string MediaType
    {
        get; private set;
    } = string.Empty;

    /// <summary>Gets the If-Match header of the last request, or null when it had none.</summary>
    public string? IfMatch
    {
        get; private set;
    }

    /// <summary>Creates an API that replies with the JSON body.</summary>
    public static RecordedApi Replying(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(() => ContractHttpClientTestHelper.JsonResponse(json, status));

    /// <summary>Creates an API that replies with the status and no body.</summary>
    public static RecordedApi Replying(HttpStatusCode status) => new(() => new HttpResponseMessage(status));

    /// <summary>Creates an API that replies with the response that the factory builds for each request.</summary>
    public static RecordedApi Replying(Func<HttpResponseMessage> reply) => new(reply);

    /// <inheritdoc />
    public void Dispose() => Client.Dispose();
}
