using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using System.Net;
using SharedKernel.Testing.Http;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Registers the messaging control client for an Admin session over an inspectable in-memory transport.</summary>
internal sealed class MessagingControlScenario : IDisposable
{
    /// <summary>The event every scenario controls.</summary>
    internal const string EventId = "event 1/+";

    private readonly BunitContext _context;
    private readonly RecordingHttpMessageHandler _transport;
    private readonly HttpClient _client;

    /// <summary>Registers an authenticated Admin session and the typed client.</summary>
    public MessagingControlScenario(BunitContext context)
    {
        _context = context;
        context.SignInAsAdmin();
        _transport = new RecordingHttpMessageHandler(Respond);
        _client = new HttpClient(_transport, disposeHandler: false) { BaseAddress = new Uri("https://admin.example.test") };
        context.Services.AddSingleton<IMessagingControlApiClient>(new MessagingControlApiClient(_client));
    }

    /// <summary>Gets or sets the status returned for every control.</summary>
    public HttpStatusCode Status
    {
        get;
        set;
    } = HttpStatusCode.OK;

    /// <summary>Gets or sets the payload media type returned with a body, as a JSON literal.</summary>
    public string BodyContentType
    {
        get;
        set;
    } = "\"application/json\"";

    /// <summary>Gets or sets a failure that occurs on the next control request.</summary>
    public Exception? NextFailure
    {
        get;
        set;
    }

    /// <summary>Gets the captured control requests.</summary>
    public IReadOnlyList<CapturedHttpRequest> Requests => _transport.Requests;

    /// <summary>Renders the control panel of the event, waiting for its confirmation.</summary>
    internal IRenderedComponent<MessagingControlPanel> OpenPanel(MessagingControlKind kind) =>
        _context.Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, EventId)
            .Add(item => item.Kind, kind));

    /// <summary>Finds the single button whose label starts with the given text.</summary>
    internal static AngleSharp.Dom.IElement FindButton<TComponent>(IRenderedComponent<TComponent> panel, string label)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        panel.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim().StartsWith(label, StringComparison.Ordinal));

    /// <inheritdoc />
    public void Dispose()
    {
        _client.Dispose();
        _transport.Dispose();
    }

    private HttpResponseMessage Respond(CapturedHttpRequest request)
    {
        if (NextFailure is { } failure)
        {
            NextFailure = null;
            throw failure;
        }

        if (Status != HttpStatusCode.OK)
        {
            return HttpResponseFactory.Json("""{"detail":"synthetic-private-control-detail"}""", Status);
        }

        var path = request.PathAndQuery;
        if (path.EndsWith("/requeue", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        return path.EndsWith("/export", StringComparison.Ordinal)
            ? HttpResponseFactory.Json($$"""
                {"eventId":"{{EventId}}","exportedAtUtc":"2026-11-28T12:00:00Z","outbox":null,
                 "catalogDeliveries":[{"storageId":"11111111-1111-1111-1111-111111111111","eventId":"{{EventId}}","eventType":"Tours.Created+V1",
                   "recordedAt":"2026-11-28T11:00:00Z","attempts":10,"lastAttemptAt":"2026-11-28T11:30:00Z","nextAttemptAt":null,
                   "terminalAt":"2026-11-28T11:30:00Z"}]}
                """, HttpStatusCode.OK)
            : HttpResponseFactory.Json($$"""
                {"eventId":"{{EventId}}","eventType":"Tours.Created+V1","dataContentType":{{BodyContentType}},
                 "payloadEncoding":"Json","payload":"{\"tourName\":\"synthetic-body\"}"}
                """, HttpStatusCode.OK);
    }
}
