using System.Net;
using SharedKernel.Testing.Http;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Serves one fixed delivery page, accepts every control with no content, and records each read query string.</summary>
internal sealed class MessagingTriagePageScenario : IDisposable
{
    private readonly RecordingHttpMessageHandler _transport;
    private readonly HttpClient _client;
    private readonly List<string> _queries = [];

    /// <summary>Registers the delivery and control clients for the rendered page.</summary>
    public MessagingTriagePageScenario(BunitContext context, string page)
    {
        _transport = new RecordingHttpMessageHandler(request =>
        {
            if (request.Method != HttpMethod.Get)
            {
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            _queries.Add(request.Message.RequestUri?.Query ?? string.Empty);
            return HttpResponseFactory.Json(page, HttpStatusCode.OK);
        });
        _client = new HttpClient(_transport, disposeHandler: false) { BaseAddress = new Uri("https://admin.example.test") };
        context.Services.AddSingleton<IMessagingHealthApiClient>(new MessagingHealthApiClient(_client));
        context.Services.AddSingleton<IMessagingControlApiClient>(new MessagingControlApiClient(_client));
    }

    /// <summary>Gets the query strings sent so far.</summary>
    public IReadOnlyList<string> Queries => _queries;

    /// <inheritdoc />
    public void Dispose()
    {
        _client.Dispose();
        _transport.Dispose();
    }
}
