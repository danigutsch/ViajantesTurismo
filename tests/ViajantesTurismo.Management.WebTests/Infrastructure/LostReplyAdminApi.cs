using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Testing.Http;
using ViajantesTurismo.Management.Web;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Management.WebTests.Infrastructure;

/// <summary>
/// Keeps records and their entity tags in memory behind the Admin API routes, and can lose a request or the reply to a request that it
/// carried out.
/// </summary>
internal sealed class LostReplyAdminApi : IDisposable
{
    private readonly Dictionary<string, JsonObject> _records = new(StringComparer.Ordinal);
    private readonly RecordingHttpMessageHandler _transport;
    private readonly ConflictCodeHandler _conflictCodes;
    private readonly HttpClient _client;
    private readonly BunitContext _context;

    /// <summary>Registers the API clients and the services of the pages over an API with no records.</summary>
    public LostReplyAdminApi(BunitContext context)
    {
        _context = context;
        _transport = new RecordingHttpMessageHandler(Respond);
        _conflictCodes = new ConflictCodeHandler { InnerHandler = _transport };
        _client = new HttpClient(_conflictCodes, disposeHandler: false) { BaseAddress = new Uri("https://admin.example.test") };
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddSingleton(TimeProvider.System);
        context.Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        context.Services.AddSingleton<IToursApiClient>(new ToursApiClient(_client));
        context.Services.AddSingleton<ICustomersApiClient>(new CustomersApiClient(_client, NullLogger<CustomersApiClient>.Instance));
        context.Services.AddSingleton<IStaffDirectoryApiClient>(new StaffDirectoryApiClient(_client));
        context.Services.AddSingleton<ISubjectRequestApiClient>(new SubjectRequestApiClient(_client));
    }

    /// <summary>Gets or sets whether the next write is carried out and its reply is lost.</summary>
    public bool LosesNextReply
    {
        get; set;
    }

    /// <summary>Gets or sets whether the next write is lost before the API sees it.</summary>
    public bool LosesNextRequest
    {
        get; set;
    }

    /// <summary>Gets or sets the status that answers every read of one record, instead of the record.</summary>
    public HttpStatusCode? ReadFailure
    {
        get; set;
    }

    /// <summary>Gets or sets the answer that refuses the next create or update.</summary>
    public Func<HttpResponseMessage>? NextRefusal
    {
        get; set;
    }

    /// <summary>Gets or sets what someone else does to the only record right before the API handles the next update.</summary>
    public Action<JsonObject>? BeforeNextUpdate
    {
        get; set;
    }

    /// <summary>Gets the address that the page shows.</summary>
    public string PageAddress => _context.Services.GetRequiredService<BunitNavigationManager>().Uri;

    /// <summary>Gets the writes in order, as method and path.</summary>
    public IReadOnlyList<string> Writes =>
        [.. _transport.Requests.Where(request => request.Method != HttpMethod.Get).Select(request => $"{request.Method} {request.PathAndQuery}")];

    /// <summary>Refuses a write as a validation problem of one field.</summary>
    public static HttpResponseMessage ValidationProblem(string field, string message) =>
        HttpResponseFactory.Json(new JsonObject { ["errors"] = new JsonObject { [field] = new JsonArray(message) } }.ToJsonString(), HttpStatusCode.BadRequest);

    /// <summary>Changes the version of a record and none of its details, as a new booking on a tour does.</summary>
    /// <param name="record">The stored record.</param>
    public static void RaiseVersion(JsonObject record)
    {
        ArgumentNullException.ThrowIfNull(record);

        record["otherParts"] = Guid.CreateVersion7();
    }

    /// <summary>Returns the only stored record.</summary>
    public JsonObject OnlyRecord() => _records.Values.Single();

    /// <inheritdoc />
    public void Dispose()
    {
        _client.Dispose();
        _conflictCodes.Dispose();
        _transport.Dispose();
    }

    private HttpResponseMessage Respond(CapturedHttpRequest request)
    {
        if (request.Method == HttpMethod.Get)
        {
            return Answer(request.PathAndQuery);
        }

        if (request.PathAndQuery.EndsWith("/options/search", StringComparison.Ordinal))
        {
            return HttpResponseFactory.Json("""{"items":[],"total":0}""");
        }

        if (LosesNextRequest)
        {
            LosesNextRequest = false;
            throw new HttpRequestException("The request was lost.");
        }

        var response = Write(request);
        if (LosesNextReply)
        {
            LosesNextReply = false;
            response.Dispose();
            throw new HttpRequestException("The reply was lost.");
        }

        return response;
    }

    private HttpResponseMessage Answer(string path)
    {
        if (_records.TryGetValue(path, out var record))
        {
            if (ReadFailure is { } failure)
            {
                return new HttpResponseMessage(failure);
            }

            var read = HttpResponseFactory.Json(AsRead(record).ToJsonString());
            read.Headers.ETag = EntityTagOf(record);
            return read;
        }

        var listed = _records.Where(entry => entry.Key.StartsWith($"{path}/", StringComparison.Ordinal)).Select(entry => AsRead(entry.Value)).ToArray<JsonNode?>();
        return HttpResponseFactory.Json(new JsonObject
        {
            ["items"] = new JsonArray(path.EndsWith("/staff", StringComparison.Ordinal) ? [] : listed),
            ["members"] = new JsonArray(path.EndsWith("/staff", StringComparison.Ordinal) ? listed : []),
            ["activeStaffCount"] = 1,
            ["requiresSecondPerson"] = false
        }.ToJsonString());
    }

    // The reads return members that no create sends. Each contract ignores the members of the others.
    private static JsonObject AsRead(JsonObject record)
    {
        var read = record.DeepClone().AsObject();
        read["currentCustomerCount"] = 0;
        read["isActive"] = true;
        read["registeredAt"] = "2026-11-28T09:00:00Z";
        read["status"] = "AwaitingVerification";
        read["openedBy"] = "admin-1";
        read["openedAt"] = "2026-11-28T09:00:00Z";
        read["exportDeliveryCount"] = 0;
        return read;
    }

    private HttpResponseMessage Write(CapturedHttpRequest request)
    {
        if (request.Body is null || JsonNode.Parse(request.Body) is not JsonObject body)
        {
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        if (request.Method == HttpMethod.Put)
        {
            return Update(request, body);
        }

        var path = $"{request.PathAndQuery}/{body["id"]}";
        if (_records.ContainsKey(path))
        {
            return HttpResponseFactory.Json($$"""{"code":"{{ApiProblemCodes.AlreadyCreated}}"}""", HttpStatusCode.Conflict);
        }

        if (TakeRefusal() is { } refusal)
        {
            return refusal;
        }

        _records[path] = body;
        return new HttpResponseMessage(HttpStatusCode.Created) { Headers = { Location = new Uri(path, UriKind.Relative) } };
    }

    private HttpResponseMessage Update(CapturedHttpRequest request, JsonObject body)
    {
        var path = request.PathAndQuery;
        var changeByOthers = BeforeNextUpdate;
        BeforeNextUpdate = null;
        changeByOthers?.Invoke(_records[path]);
        if (TakeRefusal() is { } refusal)
        {
            return refusal;
        }

        if (request.Message.Headers.IfMatch is not { Count: > 0 } ifMatch)
        {
            return new HttpResponseMessage(HttpStatusCode.PreconditionRequired);
        }

        if (!ifMatch.Contains(EntityTagHeaderValue.Any) && !ifMatch.Contains(EntityTagOf(_records[path])))
        {
            return new HttpResponseMessage(HttpStatusCode.PreconditionFailed);
        }

        body["id"] = _records[path]["id"]?.DeepClone();
        _records[path] = body;
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    private static EntityTagHeaderValue EntityTagOf(JsonObject record) =>
        new($"\"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(record.ToJsonString())))}\"");

    private HttpResponseMessage? TakeRefusal()
    {
        var refusal = NextRefusal;
        NextRefusal = null;
        return refusal?.Invoke();
    }
}
