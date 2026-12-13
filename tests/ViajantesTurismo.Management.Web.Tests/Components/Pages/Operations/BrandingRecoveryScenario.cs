using System.Net;
using SharedKernel.Testing.Http;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Registers the Branding recovery client over an inspectable in-memory Admin API transport.</summary>
internal sealed class BrandingRecoveryScenario : IDisposable
{
    /// <summary>The watermark epoch the scenario projection holds.</summary>
    public const string Epoch = "0199f0aa-0000-7000-8000-000000000001";

    /// <summary>A ready projection holding revision 4.</summary>
    public const string Ready = $$"""{"isRecovering":false,"sourceEpoch":"{{Epoch}}","sourceRevision":4}""";

    /// <summary>A recovering projection still holding revision 4.</summary>
    public const string Recovering = $$"""
        {"isRecovering":true,"recoveringSince":"2026-11-28T09:00:00Z","sourceEpoch":"{{Epoch}}","sourceRevision":4}
        """;

    private readonly RecordingHttpMessageHandler _transport;
    private readonly HttpClient _client;
    private string _lastStatus = Ready;

    /// <summary>Registers the client and answers status reads with the given payloads in order, repeating the last.</summary>
    public BrandingRecoveryScenario(BunitContext context, params string[] statuses)
    {
        Statuses = new Queue<string>(statuses);
        _transport = new RecordingHttpMessageHandler(Respond);
        _client = new HttpClient(_transport, disposeHandler: false) { BaseAddress = new Uri("https://admin.example.test") };
        context.Services.AddSingleton<IBrandingProjectionRecoveryApiClient>(new BrandingProjectionRecoveryApiClient(_client));
    }

    /// <summary>Gets the status payloads still to be returned.</summary>
    public Queue<string> Statuses
    {
        get;
    }

    /// <summary>Gets or sets the API response status for an action.</summary>
    public HttpStatusCode ActionStatus
    {
        get;
        set;
    } = HttpStatusCode.NoContent;

    /// <summary>Gets or sets a failure that occurs on the next action request.</summary>
    public Exception? NextActionFailure
    {
        get;
        set;
    }

    /// <summary>Gets or sets the API response status for a status read.</summary>
    public HttpStatusCode ReadStatus
    {
        get;
        set;
    } = HttpStatusCode.OK;

    /// <summary>Gets or sets a failure that occurs on the next status read.</summary>
    public Exception? NextReadFailure
    {
        get;
        set;
    }

    /// <summary>Gets the captured action requests.</summary>
    public IReadOnlyList<CapturedHttpRequest> Actions => [.. _transport.Requests.Where(request => request.Method == HttpMethod.Post)];

    /// <summary>Gets the captured status reads.</summary>
    public IReadOnlyList<CapturedHttpRequest> Reads => [.. _transport.Requests.Where(request => request.Method == HttpMethod.Get)];

    /// <inheritdoc />
    public void Dispose()
    {
        _client.Dispose();
        _transport.Dispose();
    }

    private HttpResponseMessage Respond(CapturedHttpRequest request)
    {
        if (request.Method == HttpMethod.Get)
        {
            if (NextReadFailure is { } readFailure)
            {
                NextReadFailure = null;
                throw readFailure;
            }

            if (ReadStatus != HttpStatusCode.OK)
            {
                return HttpResponseFactory.Json("""{"detail":"synthetic-private-recovery-detail"}""", ReadStatus);
            }

            if (Statuses.TryDequeue(out var next))
            {
                _lastStatus = next;
            }

            return HttpResponseFactory.Json(_lastStatus, HttpStatusCode.OK);
        }

        if (NextActionFailure is { } failure)
        {
            NextActionFailure = null;
            throw failure;
        }

        return ActionStatus == HttpStatusCode.NoContent
            ? new HttpResponseMessage(ActionStatus)
            : HttpResponseFactory.Json("""{"detail":"synthetic-private-recovery-detail"}""", ActionStatus);
    }
}
