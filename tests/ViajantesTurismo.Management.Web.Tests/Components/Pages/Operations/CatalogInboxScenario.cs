using SharedKernel.Testing.Http;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Registers the real Catalog inbox operations client over an in-memory transport.</summary>
internal sealed class CatalogInboxScenario : IDisposable
{
    private readonly HttpMessageHandler _transport;
    private readonly HttpClient _client;

    private CatalogInboxScenario(BunitContext context, HttpMessageHandler transport)
    {
        _transport = transport;
        _client = new HttpClient(transport) { BaseAddress = new Uri("https://catalog.example.test") };
        context.Services.AddSingleton<ICatalogInboxOperationsApiClient>(new CatalogInboxOperationsApiClient(_client));
    }

    /// <summary>Gets the captured requests of a scenario that answers from a function.</summary>
    public IReadOnlyList<CapturedHttpRequest> Requests => ((RecordingHttpMessageHandler)_transport).Requests;

    /// <summary>Registers the client over responses chosen per request.</summary>
    public static CatalogInboxScenario Serving(BunitContext context, Func<CapturedHttpRequest, HttpResponseMessage> respond) =>
        new(context, new RecordingHttpMessageHandler(respond));

    /// <summary>Registers the client over a transport the scenario disposes.</summary>
    public static CatalogInboxScenario Serving(BunitContext context, HttpMessageHandler transport) => new(context, transport);

    /// <inheritdoc />
    public void Dispose() => _client.Dispose();
}
