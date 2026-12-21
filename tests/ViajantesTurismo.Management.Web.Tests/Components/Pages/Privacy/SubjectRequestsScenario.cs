using System.Net;
using SharedKernel.Testing.Http;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Privacy;

/// <summary>Registers the subject request client over an inspectable in-memory Admin API transport.</summary>
internal sealed class SubjectRequestsScenario : IDisposable
{
    /// <summary>The synthetic case identifier.</summary>
    public const string CaseId = "0199f0aa-0000-7000-8000-0000000000c1";

    /// <summary>The synthetic customer identifier.</summary>
    public const string CustomerId = "0199f0aa-0000-7000-8000-0000000000a1";

    private readonly RecordingHttpMessageHandler _transport;
    private readonly HttpClient _client;
    private string _lastList = List();

    /// <summary>Registers the client and answers list reads with the given payloads in order, repeating the last.</summary>
    public SubjectRequestsScenario(BunitContext context, params string[] lists)
    {
        Lists = new Queue<string>(lists);
        _transport = new RecordingHttpMessageHandler(Respond);
        _client = new HttpClient(_transport, disposeHandler: false) { BaseAddress = new Uri("https://admin.example.test") };
        context.Services.AddSingleton<ISubjectRequestApiClient>(new SubjectRequestApiClient(_client));
        context.Services.AddSingleton<ICustomersApiClient>(Customers);
        context.Services.AddSingleton(TimeProvider.System);
    }

    /// <summary>Gets the customers that can be looked up, which starts with the subject of the case.</summary>
    public FakeCustomersApiClient Customers
    {
        get;
    } = SubjectRequestsTestData.Customers();

    /// <summary>Gets the list payloads still to be returned.</summary>
    public Queue<string> Lists
    {
        get;
    }

    /// <summary>Gets or sets the API response status for an action.</summary>
    public HttpStatusCode ActionStatus
    {
        get;
        set;
    } = HttpStatusCode.NoContent;

    /// <summary>Gets or sets the API response status for list reads.</summary>
    public HttpStatusCode ListStatus
    {
        get;
        set;
    } = HttpStatusCode.OK;

    /// <summary>Gets or sets the export payload, or <see langword="null" /> for the default export.</summary>
    public string? ExportPayload
    {
        get;
        set;
    }

    /// <summary>Gets or sets a failure that occurs on the next request.</summary>
    public Exception? NextFailure
    {
        get;
        set;
    }

    /// <summary>Gets the captured action requests.</summary>
    public IReadOnlyList<CapturedHttpRequest> Actions => [.. _transport.Requests.Where(request => request.Method == HttpMethod.Post)];

    /// <summary>One verified erasure request, ready to be requested.</summary>
    public static string VerifiedErasure => List("Erasure", "Verified");

    /// <summary>One erasure request waiting for its approval.</summary>
    public static string ErasureAwaitingApproval => List("Erasure", "AwaitingErasureApproval");

    /// <summary>One verified access request, whose export can be delivered.</summary>
    public static string VerifiedAccess => List("Access", "Verified");

    /// <summary>One access request whose identity is not yet verified.</summary>
    public static string UnverifiedAccess => List("Access", "AwaitingVerification");

    /// <summary>Builds a list payload with one case, or none.</summary>
    /// <param name="kind">The request kind.</param>
    /// <param name="status">The status.</param>
    /// <param name="extra">Extra JSON members, starting with a comma.</param>
    /// <returns>The JSON payload.</returns>
    public static string List(string? kind = null, string? status = null, string extra = "") => kind is null
        ? """{"items":[]}"""
        : $$"""
            {"items":[{"id":"{{CaseId}}","kind":"{{kind}}","subjectCustomerId":"{{CustomerId}}","caseReference":"case-1",
              "status":"{{status}}","receivedAt":"2026-11-27T09:00:00Z","openedBy":"admin-1","openedAt":"2026-11-28T09:00:00Z",
              "exportDeliveryCount":0{{extra}}}]}
            """;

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

        if (request.Method == HttpMethod.Get)
        {
            if (ListStatus != HttpStatusCode.OK)
            {
                return new HttpResponseMessage(ListStatus);
            }

            if (Lists.TryDequeue(out var next))
            {
                _lastList = next;
            }

            return HttpResponseFactory.Json(_lastList, HttpStatusCode.OK);
        }

        if (request.Message.RequestUri?.AbsolutePath.EndsWith("/access-export", StringComparison.Ordinal) == true && ActionStatus == HttpStatusCode.NoContent)
        {
            if (ExportPayload is { } payload)
            {
                return HttpResponseFactory.Json(payload, HttpStatusCode.OK);
            }

            return HttpResponseFactory.Json($$"""
                {"caseId":"{{CaseId}}","subjectCustomerId":"{{CustomerId}}","generatedAt":"2026-11-28T10:00:00Z","documents":[
                  {"documentId":"0199f0aa-0000-7000-8000-0000000000d1","documentLineageId":"0199f0aa-0000-7000-8000-0000000000d2",
                   "bookingId":"0199f0aa-0000-7000-8000-0000000000b1","type":"BookingConfirmationContract","status":"Finalized",
                   "revision":1,"createdAt":"2026-11-01T00:00:00Z"}],
                 "customer":{"firstName":"Ana","lastName":"Silva","gender":"Female","birthDate":"1990-01-02","nationality":"Brazilian",
                  "occupation":"Engineer","nationalId":"A123","idNationality":"BRA","email":"ana@example.test","mobile":"+5511999999999",
                  "street":"Rua 1","neighborhood":"Centro","postalCode":"01000","city":"Sao Paulo","state":"SP","country":"BR",
                  "weightKg":60,"heightCentimeters":165,"bikeType":"Regular","roomType":"DoubleOccupancy","bedType":"SingleBed",
                  "emergencyContactWithheld":true,"companionWithheld":false,"isAnonymized":false},
                 "bookings":[{"bookingId":"0199f0aa-0000-7000-8000-0000000000b1","status":"Completed","role":"Companion",
                  "notesWithheld":true,"financialRecordsRestricted":true}]}
                """, HttpStatusCode.OK);
        }

        if (ActionStatus == HttpStatusCode.NoContent && request.Message.RequestUri?.AbsolutePath == "/api/v1/privacy/subject-requests")
        {
            return new HttpResponseMessage(HttpStatusCode.Created);
        }

        return ActionStatus == HttpStatusCode.NoContent
            ? new HttpResponseMessage(ActionStatus)
            : HttpResponseFactory.Json("""{"detail":"synthetic-private-detail"}""", ActionStatus);
    }
}
