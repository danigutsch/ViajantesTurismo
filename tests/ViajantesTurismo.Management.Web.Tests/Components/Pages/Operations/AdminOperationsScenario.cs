using System.Net;
using SharedKernel.Testing.Http;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>An Admin API served over an in-memory transport to the typed operations clients of a page.</summary>
internal sealed class AdminOperationsScenario : IDisposable
{
    private readonly HttpMessageHandler _transport;
    private readonly HttpClient _client;

    private AdminOperationsScenario(HttpMessageHandler transport)
    {
        _transport = transport;
        _client = new HttpClient(transport) { BaseAddress = new Uri("https://admin.example.test") };
    }

    /// <summary>Gets the captured requests of a scenario that answers from a function or a body.</summary>
    public IReadOnlyList<CapturedHttpRequest> Requests => ((RecordingHttpMessageHandler)_transport).Requests;

    /// <summary>Registers the messaging health client; every request succeeds with the same body.</summary>
    public static AdminOperationsScenario Messaging(BunitContext context, string body) => Messaging(context, Answering(body));

    /// <summary>Registers the messaging health client over responses chosen per request.</summary>
    public static AdminOperationsScenario Messaging(BunitContext context, Func<CapturedHttpRequest, HttpResponseMessage> respond) =>
        Messaging(context, new RecordingHttpMessageHandler(respond));

    /// <summary>Registers the messaging health client over a transport the scenario disposes.</summary>
    public static AdminOperationsScenario Messaging(BunitContext context, HttpMessageHandler transport)
    {
        var scenario = new AdminOperationsScenario(transport);
        context.Services.AddSingleton<IMessagingHealthApiClient>(new MessagingHealthApiClient(scenario._client));
        return scenario;
    }

    /// <summary>Registers the document maintenance and messaging health clients of the overview.</summary>
    public static AdminOperationsScenario Dashboard(BunitContext context, Func<CapturedHttpRequest, HttpResponseMessage> respond)
    {
        var scenario = Messaging(context, respond);
        context.Services.AddSingleton<IDocumentMaintenanceApiClient>(new DocumentMaintenanceApiClient(scenario._client));
        return scenario;
    }

    /// <summary>Registers the overview clients; maintenance and messaging reads each succeed with their own body.</summary>
    public static AdminOperationsScenario Dashboard(BunitContext context, string maintenance, string messaging) =>
        Dashboard(context, request => HttpResponseFactory.Json(
            request.Message.RequestUri?.AbsolutePath == "/api/v1/operations/document-maintenance" ? maintenance : messaging,
            HttpStatusCode.OK));

    /// <summary>Registers the maintenance history and timeline clients over responses chosen per request.</summary>
    public static AdminOperationsScenario MaintenanceHistory(BunitContext context, Func<CapturedHttpRequest, HttpResponseMessage> respond) =>
        MaintenanceHistory(context, new RecordingHttpMessageHandler(respond));

    /// <summary>Registers the maintenance history and timeline clients over a transport the scenario disposes.</summary>
    public static AdminOperationsScenario MaintenanceHistory(BunitContext context, HttpMessageHandler transport)
    {
        var scenario = new AdminOperationsScenario(transport);
        var client = new DocumentMaintenanceApiClient(scenario._client);
        context.Services.AddSingleton<IDocumentMaintenanceApiClient>(client);
        context.Services.AddSingleton<IDocumentMaintenanceTimelineApiClient>(client);
        return scenario;
    }

    /// <inheritdoc />
    public void Dispose() => _client.Dispose();

    private static Func<CapturedHttpRequest, HttpResponseMessage> Answering(string body) =>
        _ => HttpResponseFactory.Json(body, HttpStatusCode.OK);
}
