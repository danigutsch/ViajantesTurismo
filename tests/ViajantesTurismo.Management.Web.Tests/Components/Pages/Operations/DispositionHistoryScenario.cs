using System.Net;
using SharedKernel.Testing.Http;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Registers the disposition history client over an inspectable in-memory Admin API transport.</summary>
internal sealed class DispositionHistoryScenario : IDisposable
{
    /// <summary>The lineage the scenario summary marks for regeneration.</summary>
    public const string Lineage = "0199f0aa-0000-7000-8000-0000000000b1";

    /// <summary>Text the scenario puts in every refusal body; no page may show it.</summary>
    public const string PrivateDetail = "synthetic-private-disposition-detail";

    /// <summary>Text the scenario export file holds; no page may show it.</summary>
    public const string FileMarker = "synthetic-export-content";

    /// <summary>An export file body that is recognisable in a captured request.</summary>
    public const string File = $$"""{"format":"viajantes-turismo.document-disposition-history","note":"{{FileMarker}}"}""";

    private const string Watermark = """
        {"id":"0199f0aa-0000-7000-8000-0000000000a1","completeThrough":"2026-11-30T09:00:00+00:00","recordedBy":"staff-1","recordedAt":"2026-11-30T10:00:00+00:00"}
        """;

    private const string Summary = $$"""
        {"completeThrough":"2026-11-30T09:00:00+00:00","applied":3,"alreadyApplied":2,"alreadyPresent":7,"regenerationRequired":1,
         "kinds":[{"kind":"Finalized","applied":1,"alreadyApplied":0,"regenerationRequired":1},{"kind":"Purged","applied":2,"alreadyApplied":2,"regenerationRequired":0}],
         "regenerationLineageIds":["{{Lineage}}"]}
        """;

    private readonly RecordingHttpMessageHandler _transport;
    private readonly HttpClient _client;

    /// <summary>Registers the client; every operation succeeds until a refusal or failure is set.</summary>
    public DispositionHistoryScenario(BunitContext context)
    {
        _transport = new RecordingHttpMessageHandler(Respond);
        _client = new HttpClient(_transport, disposeHandler: false) { BaseAddress = new Uri("https://admin.example.test") };
        context.Services.AddSingleton<IDispositionHistoryApiClient>(new DispositionHistoryApiClient(_client));
    }

    /// <summary>Gets or sets the API response status of every operation.</summary>
    public HttpStatusCode Status
    {
        get;
        set;
    } = HttpStatusCode.OK;

    /// <summary>Gets or sets the field a <c>400</c> response names.</summary>
    public string ValidationField
    {
        get;
        set;
    } = "file";

    /// <summary>Gets or sets a failure that occurs on the next request.</summary>
    public Exception? NextFailure
    {
        get;
        set;
    }

    /// <summary>Gets the captured requests.</summary>
    public IReadOnlyList<CapturedHttpRequest> Requests => _transport.Requests;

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

        if (Status == HttpStatusCode.BadRequest)
        {
            return HttpResponseFactory.Json(
                $$$"""{"title":"One or more validation errors occurred.","status":400,"errors":{"{{{ValidationField}}}":["{{{PrivateDetail}}}"]}}""",
                Status);
        }

        if (Status != HttpStatusCode.OK)
        {
            return HttpResponseFactory.Json($$"""{"detail":"{{PrivateDetail}}"}""", Status);
        }

        return HttpResponseFactory.Json(
            request.PathAndQuery.Contains("/replay", StringComparison.Ordinal) ? Summary : Watermark,
            HttpStatusCode.OK);
    }
}
