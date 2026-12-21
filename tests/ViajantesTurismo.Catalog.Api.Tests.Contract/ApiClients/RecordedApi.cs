using System.Net;
using SharedKernel.Testing.Contracts;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>An API that gives every request the same reply and remembers the last request.</summary>
internal sealed class RecordedApi : IDisposable
{
    private RecordedApi(Func<HttpResponseMessage> reply) =>
        Client = ContractHttpClientTestHelper.CreateClient(message =>
        {
            Path = message.RequestUri?.PathAndQuery ?? string.Empty;
            Request = $"{message.Method} {Path}";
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

    /// <summary>Creates an API that replies with the JSON body.</summary>
    public static RecordedApi Replying(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(() => ContractHttpClientTestHelper.JsonResponse(json, status));

    /// <summary>Creates an API that replies with the status and no body.</summary>
    public static RecordedApi Replying(HttpStatusCode status) => new(() => new HttpResponseMessage(status));

    /// <inheritdoc />
    public void Dispose() => Client.Dispose();
}
