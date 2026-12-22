using System.Net;
using SharedKernel.Testing.Http;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Serves the Catalog Gallery and Admin messaging reads for one workflow over in-memory transports.</summary>
internal sealed class WorkflowTraceScenario : IDisposable
{
    /// <summary>The workflow, which is also the placement intent and original wake.</summary>
    internal const string Workflow = "0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091";

    /// <summary>The Catalog tour that owns the placement.</summary>
    internal const string Tour = "11111111-2222-3333-4444-555555555555";

    /// <summary>A delivery or outbox page without rows.</summary>
    internal const string NoRows = """{"rows":[],"nextRecordedAt":null,"nextStorageId":null}""";

    private readonly RecordingHttpMessageHandler _transport;
    private readonly HttpClient _catalog;
    private readonly HttpClient _admin;

    /// <summary>Registers both typed clients for an Admin session.</summary>
    public WorkflowTraceScenario(BunitContext context)
    {
        _transport = new RecordingHttpMessageHandler(Respond);
        _catalog = new HttpClient(_transport, disposeHandler: false) { BaseAddress = new Uri("https://catalog.example.test") };
        _admin = new HttpClient(_transport, disposeHandler: false) { BaseAddress = new Uri("https://admin.example.test") };
        context.Services.AddSingleton<ICatalogGalleryOperationsApiClient>(new CatalogGalleryOperationsApiClient(_catalog));
        context.Services.AddSingleton<IMessagingHealthApiClient>(new MessagingHealthApiClient(_admin));
    }

    /// <summary>Gets or sets the placement body, or null for a 404.</summary>
    public string? Placement
    {
        get; set;
    } = $$$"""
        {"catalogTourId":"{{{Tour}}}","sequence":2,"intentId":"{{{Workflow}}}","status":0,"revision":null,
         "acceptedAt":"2026-11-28T10:00:00Z","terminalAt":null,
         "originalWake":{"recordedAt":"2026-11-28T10:00:00Z","publishedAt":null,"failedAttempts":2,
                         "lastAttemptAt":"2026-11-28T10:05:00Z","nextAttemptAt":"2026-11-28T10:10:00Z"}}
        """;

    /// <summary>Gets or sets the pending wakes for the workflow.</summary>
    public string Wakes
    {
        get; set;
    } = $$"""[{"eventId":"{{Workflow}}","recordedAt":"2026-11-28T10:00:00Z","failedAttempts":2,"lastAttemptAt":"2026-11-28T10:05:00Z","nextAttemptAt":"2026-11-28T10:10:00Z"}]""";

    /// <summary>Gets or sets the Catalog delivery rows for the workflow.</summary>
    public string Deliveries
    {
        get; set;
    } = $$"""
        {"rows":[{"storageId":"22222222-2222-2222-2222-222222222222","eventId":"admin-event","eventType":"Tours.Changed+V1",
          "workflowCorrelationId":"{{Workflow}}","recordedAt":"2026-11-28T09:00:00Z","attempts":10,
          "lastAttemptAt":"2026-11-28T09:30:00Z","nextAttemptAt":null,"terminalAt":"2026-11-28T09:30:00Z"}],
         "nextRecordedAt":null,"nextStorageId":null}
        """;

    /// <summary>Gets or sets the Admin outbox page for the workflow.</summary>
    public string Outbox
    {
        get; set;
    } = NoRows;

    /// <summary>Gets or sets a failure thrown by every Catalog Gallery read.</summary>
    public Exception? GalleryFailure
    {
        get; set;
    }

    /// <summary>Gets or sets the status returned by the Admin outbox read.</summary>
    public HttpStatusCode OutboxStatus
    {
        get; set;
    } = HttpStatusCode.OK;

    /// <summary>Gets the captured request paths.</summary>
    public IReadOnlyList<string> Paths => [.. _transport.Requests.Select(static request => request.PathAndQuery)];

    /// <inheritdoc />
    public void Dispose()
    {
        _catalog.Dispose();
        _admin.Dispose();
        _transport.Dispose();
    }

    private HttpResponseMessage Respond(CapturedHttpRequest request)
    {
        var path = request.PathAndQuery;
        if (GalleryFailure is { } failure && path.Contains("/catalog/operations/gallery/", StringComparison.Ordinal))
        {
            throw failure;
        }

        if (path.Contains("/original-wakes/", StringComparison.Ordinal))
        {
            return Placement is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : HttpResponseFactory.Json(Placement, HttpStatusCode.OK);
        }

        if (path.Contains("/pending-wakes", StringComparison.Ordinal))
        {
            return HttpResponseFactory.Json(Wakes, HttpStatusCode.OK);
        }

        if (path.Contains("/messaging/outbox", StringComparison.Ordinal))
        {
            return HttpResponseFactory.Json(Outbox, OutboxStatus);
        }

        return HttpResponseFactory.Json(Deliveries, HttpStatusCode.OK);
    }
}
